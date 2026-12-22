using Avalonia;
using Hub.Nucleo;

namespace Hub;

static class Program
{
    public static InstanciaUnica Instancia { get; private set; } = null!;

    [STAThread]
    public static void Main(string[] args)
    {
        using var instancia = Instancia = new InstanciaUnica();
        var sair = args.Contains("--sair");
        if (!instancia.Primeira) instancia.Enviar(sair ? InstanciaUnica.Sair : InstanciaUnica.Mostrar);
        else if (!sair) BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}
