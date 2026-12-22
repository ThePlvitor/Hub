using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Hub.Telas;

public partial class Mensagem : Window
{
    public Mensagem() => InitializeComponent();

    static Mensagem Criar(string titulo, string texto, string sim)
    {
        var m = new Mensagem();
        m.Titulo.Text = titulo;
        m.Texto.Text = texto;
        m.BotaoSim.Content = sim;
        return m;
    }

    public static Task<bool> Perguntar(Window dona, string titulo, string texto, string sim, string nao)
    {
        var m = Criar(titulo, texto, sim);
        m.BotaoNao.Content = nao;
        return m.ShowDialog<bool>(dona);
    }

    public static Task Mostrar(Window dona, string titulo, string texto, bool tecnico = false)
    {
        var m = Criar(titulo, texto, "Fechar");
        m.BotaoNao.IsVisible = false;
        m.BotaoSim.IsCancel = true;
        if (tecnico)
        {
            m.Width = 680;
            m.Texto.FontFamily = new FontFamily("Consolas,Liberation Mono,monospace");
            m.Texto.FontSize = 13;
        }
        return m.ShowDialog(dona);
    }

    /// <summary>Mostra um aviso sem depender de outra janela estar aberta.</summary>
    public static void MostrarSozinha(string titulo, string texto)
    {
        var m = Criar(titulo, texto, "Entendi");
        m.BotaoNao.IsVisible = false;
        m.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        m.Show();
    }

    void AoConfirmar(object? s, RoutedEventArgs e) => Close(true);
    void AoNegar(object? s, RoutedEventArgs e) => Close(false);
}
