using System.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;

namespace Hub.Nucleo;

public enum Estado { Parado, Iniciando, Rodando }

/// <summary>O processo de um aplicativo: liga, acompanha, guarda o registro e para.</summary>
public sealed class Execucao(string id, string pastaLogs)
{
    static readonly TimeSpan Limite = TimeSpan.FromSeconds(60);
    readonly Lock trava = new();
    Process? processo;
    StreamWriter? log;

    public Estado Estado { get; private set; }
    public bool EhServidor { get; private set; }
    public string ArquivoLog => Path.Combine(pastaLogs, id + ".log");
    public event Action? Mudou;

    /// <summary>Liga o servidor escondido e espera o endereço responder.</summary>
    public async Task IniciarServidor(string pasta, string comando, Uri endereco)
    {
        var (arquivo, args) = Resolver(pasta, comando);
        var info = new ProcessStartInfo
        {
            WorkingDirectory = pasta,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (OperatingSystem.IsWindows() && Path.GetExtension(arquivo).ToLowerInvariant() is ".bat" or ".cmd")
        {
            info.FileName = "cmd.exe";
            info.Arguments = $"/d /s /c \"\"{arquivo}\" {args}\"";
        }
        else (info.FileName, info.Arguments) = (arquivo, args);

        Directory.CreateDirectory(pastaLogs);
        lock (trava)
        {
            log?.Dispose();
            log = new StreamWriter(new FileStream(ArquivoLog, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        }

        EhServidor = true;
        var p = Lancar(info, comando);
        p.OutputDataReceived += (_, e) => Registrar(e.Data);
        p.ErrorDataReceived += (_, e) => Registrar(e.Data);
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        p.StandardInput.Close();
        GrupoDeProcessos.Incluir(p);

        var relogio = Stopwatch.StartNew();
        while (!await Responde(endereco))
        {
            if (processo != p) throw new ErroHub("O aplicativo parou antes de abrir.\n\n" + FimDoLog());
            if (relogio.Elapsed > Limite)
            {
                Parar();
                throw new ErroHub($"O aplicativo ligou, mas {endereco} não respondeu em {Limite.TotalSeconds:0} segundos. Confira o endereço em Configurar.\n\n" + FimDoLog());
            }
            await Task.Delay(200);
        }
        if (processo != p) throw new ErroHub("O aplicativo parou logo depois de ligar.\n\n" + FimDoLog());
        Definir(Estado.Rodando);
    }

    /// <summary>Abre um programa com janela própria. Ele continua aberto mesmo se o Hub fechar.</summary>
    public void IniciarPrograma(string pasta, string comando)
    {
        var (arquivo, args) = Resolver(pasta, comando);
        EhServidor = false;
        Lancar(new ProcessStartInfo(arquivo, args) { WorkingDirectory = pasta, UseShellExecute = true }, comando);
        Definir(processo is null ? Estado.Parado : Estado.Rodando);
    }

    Process Lancar(ProcessStartInfo info, string comando)
    {
        Definir(Estado.Iniciando);
        var p = new Process { StartInfo = info, EnableRaisingEvents = true };
        p.Exited += (_, _) => { if (Interlocked.CompareExchange(ref processo, null, p) == p) Definir(Estado.Parado); };
        processo = p;
        try
        {
            p.Start();
            return p;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            processo = null;
            Definir(Estado.Parado);
            throw new ErroHub($"Não consegui executar \"{comando}\".\n\n{e.Message}");
        }
    }

    public void Parar()
    {
        var p = Interlocked.Exchange(ref processo, null);
        if (p is null) return;
        try
        {
            p.Kill(entireProcessTree: true);
            p.WaitForExit(5000);
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or AggregateException) { }
        Definir(Estado.Parado);
    }

    void Definir(Estado e)
    {
        Estado = e;
        Mudou?.Invoke();
    }

    void Registrar(string? linha)
    {
        if (linha is null) return;
        lock (trava) log?.WriteLine(linha);
    }

    public string LerLog()
    {
        if (!File.Exists(ArquivoLog)) return "";
        using var f = new FileStream(ArquivoLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (f.Length > 200_000) f.Seek(-200_000, SeekOrigin.End);
        return new StreamReader(f).ReadToEnd();
    }

    string FimDoLog()
    {
        // As últimas linhas chegam por outra thread, um instante depois de o processo sair.
        Thread.Sleep(150);
        return string.Join('\n', LerLog().Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(12)).Trim();
    }

    public static async Task<bool> Responde(Uri endereco)
    {
        using var c = new TcpClient();
        using var limite = new CancellationTokenSource(1000);
        try
        {
            await c.ConnectAsync(endereco.Host, endereco.Port, limite.Token);
            return true;
        }
        catch (Exception e) when (e is SocketException or OperationCanceledException) { return false; }
    }

    public static (string Programa, string Args) Separar(string comando)
    {
        comando = comando.Trim();
        if (comando.StartsWith('"') && comando.IndexOf('"', 1) is > 0 and var fim)
            return (comando[1..fim], comando[(fim + 1)..].Trim());
        var espaco = comando.IndexOf(' ');
        return espaco < 0 ? (comando, "") : (comando[..espaco], comando[(espaco + 1)..].Trim());
    }

    /// <summary>Procura o programa na pasta do aplicativo e depois no PATH.</summary>
    static (string Arquivo, string Args) Resolver(string pasta, string comando)
    {
        var (programa, args) = Separar(comando);
        string[] extensoes = OperatingSystem.IsWindows() && !Path.HasExtension(programa) ? [".exe", ".cmd", ".bat"] : [""];
        var locais = new List<string> { pasta };
        if (!Path.IsPathRooted(programa) && programa.IndexOfAny(['/', '\\']) < 0)
        {
            locais.AddRange((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
            // O PATH deste processo pode ser de antes da instalação do Node.
            if (OperatingSystem.IsWindows())
                locais.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs"));
        }
        foreach (var local in locais)
            foreach (var ext in extensoes)
            {
                var candidato = Path.Combine(local.Trim('"'), programa + ext);
                if (File.Exists(candidato)) return (Path.GetFullPath(candidato), args);
            }

        throw new ErroHub(programa.ToLowerInvariant() switch
        {
            "node" or "npm" or "npx" => "Este aplicativo precisa do Node.js, que não está instalado. Baixe a versão LTS em https://nodejs.org, instale e tente de novo.",
            "python" or "py" => "Este aplicativo precisa do Python, que não está instalado. Baixe em https://python.org, instale e tente de novo.",
            _ => $"Não encontrei \"{programa}\". Confira o comando em Configurar.",
        });
    }
}
