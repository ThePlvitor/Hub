using Avalonia.Controls;
using Avalonia.Interactivity;
using Hub.Nucleo;

namespace Hub.Telas;

public partial class JanelaConfigurar : Window
{
    readonly Func<Manifesto, Task> salvar = null!;
    readonly string? icone;
    readonly string textoSalvar = "";
    bool ocupado;

    public JanelaConfigurar() => InitializeComponent(); // usado só pelo visualizador de telas

    public JanelaConfigurar(Manifesto m, string? pasta, bool novo, Func<Manifesto, Task> salvar) : this()
    {
        this.salvar = salvar;
        icone = m.Icone;
        Title = Titulo.Text = novo ? "Adicionar aplicativo" : $"Configurar {m.Nome}";
        BotaoSalvar.Content = textoSalvar = novo ? "Adicionar" : "Salvar";
        CampoNome.Text = m.Nome;
        CampoDescricao.Text = m.Descricao;
        CampoComando.Text = m.Comando;
        CampoEndereco.Text = m.Endereco;
        CaixaJanela.IsChecked = m.JanelaPropria;
        CaixaInicio.IsChecked = m.IniciarComHub;
        if (pasta is null)
        {
            GrupoComando.IsVisible = false;
            AjudaEndereco.Text = "O endereço completo do site, como https://exemplo.com.";
        }
        AoMudar(null, null);
        Closing += (_, e) => e.Cancel = ocupado;
    }

    Manifesto Ler() => new()
    {
        Nome = CampoNome.Text?.Trim() ?? "",
        Descricao = Limpo(CampoDescricao),
        Icone = icone,
        Comando = Limpo(CampoComando),
        Endereco = Limpo(CampoEndereco),
        JanelaPropria = CaixaJanela.IsChecked == true,
        IniciarComHub = CaixaInicio.IsChecked == true && CaixaInicio.IsVisible,
    };

    static string? Limpo(TextBox t) => string.IsNullOrWhiteSpace(t.Text) ? null : t.Text.Trim();

    void AoMudar(object? s, TextChangedEventArgs? e)
    {
        var tipo = Ler().Tipo;
        CaixaInicio.IsVisible = tipo == TipoApp.Servidor;
        CaixaJanela.IsVisible = tipo != TipoApp.Programa;
    }

    async void AoSalvar(object? s, RoutedEventArgs e)
    {
        var m = Ler();
        var erro = m.Validar();
        if (erro is null && !GrupoComando.IsVisible && !Manifesto.EhLink(m.Endereco)) erro = "Escreva o endereço completo, como https://exemplo.com.";
        if (erro is null)
        {
            Ocupar(true);
            try
            {
                await salvar(m);
                Ocupar(false);
                Close(true);
                return;
            }
            catch (Exception ex) when (ex is ErroHub or IOException or UnauthorizedAccessException) { erro = ex.Message; }
            Ocupar(false);
        }
        Erro.Text = erro;
        Erro.IsVisible = true;
    }

    void Ocupar(bool sim)
    {
        ocupado = sim;
        BotaoSalvar.IsEnabled = BotaoCancelar.IsEnabled = !sim;
        BotaoSalvar.Content = sim ? "Copiando…" : textoSalvar;
    }

    void AoCancelar(object? s, RoutedEventArgs e) => Close(false);
}
