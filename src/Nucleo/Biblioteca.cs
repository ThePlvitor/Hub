using System.Text.Json;
using Microsoft.VisualBasic.FileIO;

namespace Hub.Nucleo;

public sealed record AppInstalado(string Pasta, Manifesto Manifesto, string? Erro)
{
    public string Id => Path.GetFileName(Pasta);
}

/// <summary>Erro com texto pronto para mostrar à pessoa.</summary>
public sealed class ErroHub(string mensagem) : Exception(mensagem);

/// <summary>A pasta Apps: cada subpasta é um aplicativo.</summary>
public sealed class Biblioteca
{
    const string PrefixoTemporario = ".copiando-";
    static readonly string[] NomesReservados = ["CON", "PRN", "AUX", "NUL",
        .. Enumerable.Range(1, 9).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })];

    public Biblioteca(string raiz)
    {
        PastaApps = Path.Combine(raiz, "Apps");
        Directory.CreateDirectory(PastaApps);
    }

    public string PastaApps { get; }

    public List<AppInstalado> Listar() => Directory.EnumerateDirectories(PastaApps)
        .Where(p => !Path.GetFileName(p).StartsWith('.'))
        .Select(Carregar)
        .OrderBy(a => a.Manifesto.Nome, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    static AppInstalado Carregar(string pasta)
    {
        try
        {
            var arquivo = Path.Combine(pasta, Manifesto.NomeArquivo);
            var m = File.Exists(arquivo) ? Manifesto.Ler(arquivo) : Detector.Detectar(pasta);
            if (string.IsNullOrWhiteSpace(m.Nome)) m.Nome = Path.GetFileName(pasta);
            m.Icone ??= Detector.AcharIcone(pasta);
            return new(pasta, m, m.Validar() is null ? null : "Falta configurar como abrir");
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return new(pasta, new Manifesto { Nome = Path.GetFileName(pasta) },
                e is JsonException ? "O hub.json está com erro" : "Não consegui ler a pasta");
        }
    }

    /// <summary>Copia o projeto para Apps. Se ele já está lá, só grava o hub.json.</summary>
    public string Adicionar(string? origem, Manifesto m)
    {
        if (m.Validar() is { } erro) throw new ErroHub(erro);

        if (origem is not null && Path.GetDirectoryName(Normalizar(origem)) is { } pai && Igual(pai, Normalizar(PastaApps)))
        {
            m.Salvar(origem);
            return origem;
        }

        var destino = Path.Combine(PastaApps, NomeDePasta(m.Nome));
        if (Directory.Exists(destino))
            throw new ErroHub($"Já existe um aplicativo na pasta \"{Path.GetFileName(destino)}\". Escolha outro nome.");
        if (origem is not null && (Contem(origem, PastaApps) || Contem(PastaApps, origem)))
            throw new ErroHub("Essa pasta contém o próprio Hub ou está dentro de outro aplicativo. Escolha a pasta de um projeto só.");

        // Copia para um nome temporário: se algo falhar no meio, não sobra um aplicativo pela metade.
        var temp = Path.Combine(PastaApps, PrefixoTemporario + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(temp);
            if (origem is not null) Copiar(new DirectoryInfo(origem), temp);
            m.Salvar(temp);
            Directory.Move(temp, destino);
        }
        catch
        {
            ApagarTemporario(temp);
            throw;
        }
        return destino;
    }

    /// <summary>Manda a pasta para a Lixeira do Windows, porque ela pode conter dados da pessoa.</summary>
    public void Remover(string pasta)
    {
        if (!Igual(Path.GetDirectoryName(Normalizar(pasta))!, Normalizar(PastaApps)))
            throw new ErroHub("Essa pasta não é de um aplicativo do Hub.");
        if (OperatingSystem.IsWindows())
            FileSystem.DeleteDirectory(pasta, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        else
            Directory.Delete(pasta, recursive: true);
    }

    static void Copiar(DirectoryInfo de, string para)
    {
        foreach (var f in de.EnumerateFiles()) f.CopyTo(Path.Combine(para, f.Name));
        foreach (var d in de.EnumerateDirectories())
        {
            // Atalhos de pasta podem apontar para um pai e nunca terminar.
            if (d.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            var sub = Path.Combine(para, d.Name);
            Directory.CreateDirectory(sub);
            Copiar(d, sub);
        }
    }

    static void ApagarTemporario(string temp)
    {
        try
        {
            if (!Directory.Exists(temp)) return;
            // O Git grava objetos como somente leitura, e o Windows se recusa a apagá-los assim.
            foreach (var f in Directory.EnumerateFiles(temp, "*", System.IO.SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(temp, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public static string NomeDePasta(string nome)
    {
        var limpo = string.Concat(nome.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? ' ' : c)).Trim(' ', '.');
        if (limpo.Length > 60) limpo = limpo[..60].TrimEnd(' ', '.');
        if (limpo.Length == 0) limpo = "Aplicativo";
        return NomesReservados.Contains(limpo.Split('.')[0].ToUpperInvariant()) ? "App " + limpo : limpo;
    }

    static string Normalizar(string p) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(p));
    static bool Igual(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
    static bool Contem(string fora, string dentro) =>
        Igual(Normalizar(fora), Normalizar(dentro)) || (Normalizar(dentro) + Path.DirectorySeparatorChar)
            .StartsWith(Path.TrimEndingDirectorySeparator(Normalizar(fora)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
