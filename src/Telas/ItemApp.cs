using System.ComponentModel;
using Avalonia.Media.Imaging;
using Hub.Nucleo;

namespace Hub.Telas;

/// <summary>Um cartão da biblioteca.</summary>
public sealed class ItemApp(AppInstalado app, Execucao execucao) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public AppInstalado App { get; } = app;
    public Execucao Execucao { get; } = execucao;
    public string Nome => App.Manifesto.Nome;
    public string Inicial => Nome[..1].ToUpperInvariant();
    public Bitmap? Imagem { get; } = CarregarImagem(app);
    public bool SemImagem => Imagem is null;

    public bool Rodando => Execucao.Estado == Estado.Rodando;
    public bool Ocupado => Execucao.Estado == Estado.Iniciando;
    public bool PodeAbrir => !Ocupado;
    public bool PodeParar => Execucao.EhServidor && Execucao.Estado != Estado.Parado;
    public bool TemLog => App.Manifesto.Tipo == TipoApp.Servidor;
    public bool TemErro => App.Erro is not null;
    public string TextoBotao => TemErro ? "Configurar" : Ocupado ? "Abrindo…" : "Abrir";
    public string Situacao => App.Erro ?? (Rodando ? "Ligado" : App.Manifesto.Descricao ?? App.Manifesto.Tipo switch
    {
        TipoApp.Servidor => "Aplicativo local",
        TipoApp.Programa => "Programa",
        _ => Manifesto.EhLink(App.Manifesto.Endereco) ? "Link da internet" : "Página",
    });

    public void Atualizar() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    static Bitmap? CarregarImagem(AppInstalado app)
    {
        if (app.Manifesto.Icone is not { Length: > 0 } icone) return null;
        try
        {
            using var f = File.OpenRead(Path.Combine(app.Pasta, icone));
            return Bitmap.DecodeToWidth(f, 256);
        }
        catch { return null; } // imagem ausente ou em formato desconhecido: fica a inicial
    }
}
