using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Hub.Nucleo;
using Hub.Telas;

namespace Hub;

public partial class App : Application
{
    JanelaPrincipal? janela;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
        {
            d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            janela = new JanelaPrincipal(new Biblioteca(Sistema.Raiz));
            // Ao desligar o Windows, a janela fecharia para a bandeja e seguraria o desligamento.
            d.ShutdownRequested += (_, _) => janela.Encerrar();
            if (!(d.Args ?? []).Contains("--bandeja")) janela.Show();
            _ = Program.Instancia.Escutar(m => Dispatcher.UIThread.Post(() =>
            {
                if (m == InstanciaUnica.Sair) Sair(); else Mostrar();
            }));
        }
        base.OnFrameworkInitializationCompleted();
    }

    void Mostrar()
    {
        if (janela is null) return;
        janela.Show();
        if (janela.WindowState == WindowState.Minimized) janela.WindowState = WindowState.Normal;
        janela.Activate();
    }

    public void Sair()
    {
        janela?.Encerrar();
        (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    void AoMostrar(object? s, EventArgs e) => Mostrar();
    void AoSair(object? s, EventArgs e) => Sair();
}
