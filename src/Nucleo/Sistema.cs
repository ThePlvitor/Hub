using System.Diagnostics;
using Microsoft.Win32;

namespace Hub.Nucleo;

/// <summary>O que depende do computador: pastas do Hub, navegador e início com o Windows.</summary>
public static class Sistema
{
    const string ChaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>A pasta onde o Hub.exe está. HUB_DIR troca isso durante o desenvolvimento.</summary>
    public static string Raiz { get; } = Path.GetFullPath(Environment.GetEnvironmentVariable("HUB_DIR") ?? AppContext.BaseDirectory);
    public static string PastaDados => Path.Combine(Raiz, "Dados");
    public static string PastaLogs => Path.Combine(PastaDados, "logs");

    public static void AbrirNaTela(string pastaApp, Manifesto m)
    {
        var endereco = m.Endereco!.Trim();
        if (!Manifesto.EhLink(endereco))
        {
            var arquivo = Path.GetFullPath(Path.Combine(pastaApp, endereco));
            if (!File.Exists(arquivo)) throw new ErroHub($"Não encontrei o arquivo {arquivo}.");
            endereco = new Uri(arquivo).AbsoluteUri;
        }
        if (m.JanelaPropria && NavegadorComJanela() is { } navegador)
            Process.Start(new ProcessStartInfo(navegador) { ArgumentList = { "--app=" + endereco }, UseShellExecute = false })?.Dispose();
        else
            Process.Start(new ProcessStartInfo(endereco) { UseShellExecute = true })?.Dispose();
    }

    public static void AbrirPasta(string pasta) =>
        Process.Start(new ProcessStartInfo(pasta) { UseShellExecute = true })?.Dispose();

    /// <summary>Edge ou Chrome, que sabem mostrar uma página sem abas nem barra de endereço.</summary>
    static string? NavegadorComJanela()
    {
        if (!OperatingSystem.IsWindows()) return null;
        var bases = new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData }
            .Select(Environment.GetFolderPath).ToList();
        return new[] { @"Microsoft\Edge\Application\msedge.exe", @"Google\Chrome\Application\chrome.exe" }
            .SelectMany(rel => bases.Select(b => Path.Combine(b, rel))).FirstOrDefault(File.Exists);
    }

    public static bool IniciaComWindows
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            using var k = Registry.CurrentUser.OpenSubKey(ChaveInicio);
            return k?.GetValue("Hub") is not null;
        }
        set
        {
            if (!OperatingSystem.IsWindows()) return;
            using var k = Registry.CurrentUser.CreateSubKey(ChaveInicio);
            if (value) k.SetValue("Hub", $"\"{Environment.ProcessPath}\" --bandeja");
            else k.DeleteValue("Hub", throwOnMissingValue: false);
        }
    }
}
