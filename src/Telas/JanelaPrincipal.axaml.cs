using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Hub.Nucleo;

namespace Hub.Telas;

public partial class JanelaPrincipal : Window
{
    readonly Biblioteca biblioteca = null!;
    readonly Dictionary<string, Execucao> execucoes = new(StringComparer.OrdinalIgnoreCase);
    List<ItemApp> itens = [];
    string? assinatura;
    bool encerrando;

    public JanelaPrincipal() => InitializeComponent(); // usado só pelo visualizador de telas

    public JanelaPrincipal(Biblioteca biblioteca) : this()
    {
        this.biblioteca = biblioteca;
        Recarregar();
        // Pastas colocadas em Apps pelo Explorador aparecem ao voltar para o Hub.
        Activated += (_, _) => Recarregar();
        foreach (var item in itens.Where(i => i.App.Manifesto is { IniciarComHub: true, Tipo: TipoApp.Servidor } && !i.TemErro))
            _ = Ligar(item, silencioso: true);
    }

    void Recarregar()
    {
        List<AppInstalado> apps;
        try { apps = biblioteca.Listar(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
        // Trocar os cartões no meio de um clique perderia o clique, então só troca se algo mudou.
        var nova = string.Join('\n', apps.Select(a => $"{a.Pasta}|{a.Erro}|{a.Manifesto.ParaJson()}"));
        if (nova == assinatura) return;
        assinatura = nova;
        itens = apps.Select(a => new ItemApp(a, ExecucaoDe(a.Id))).ToList();
        Lista.ItemsSource = itens;
        Vazio.IsVisible = itens.Count == 0;
    }

    Execucao ExecucaoDe(string id)
    {
        if (execucoes.TryGetValue(id, out var e)) return e;
        e = execucoes[id] = new Execucao(id, Sistema.PastaLogs);
        e.Mudou += () => Dispatcher.UIThread.Post(() => itens.Find(i => i.App.Id == id)?.Atualizar());
        return e;
    }

    static ItemApp Item(object? origem) => (ItemApp)((StyledElement)origem!).DataContext!;

    // ---- abrir e desligar ----

    async void AoAbrir(object? s, RoutedEventArgs e)
    {
        var item = Item(s);
        if (item.TemErro) { await Configurar(item); return; }
        await Tentar(async () =>
        {
            var m = item.App.Manifesto;
            switch (m.Tipo)
            {
                case TipoApp.Programa:
                    item.Execucao.IniciarPrograma(item.App.Pasta, m.Comando!);
                    break;
                case TipoApp.Servidor when !item.Rodando && !await Ligar(item, silencioso: false):
                    break;
                default:
                    Sistema.AbrirNaTela(item.App.Pasta, m);
                    break;
            }
        });
    }

    /// <returns>true se já dá para mostrar o endereço.</returns>
    async Task<bool> Ligar(ItemApp item, bool silencioso)
    {
        if (item.Execucao.Estado != Estado.Parado) return false;
        var m = item.App.Manifesto;
        var endereco = new Uri(m.Endereco!.Trim());
        try
        {
            if (await Execucao.Responde(endereco))
            {
                if (silencioso) return false;
                return await Mensagem.Perguntar(this, $"{item.Nome} já está aberto fora do Hub",
                    $"Alguma coisa já está usando {endereco}. Se for a janela preta do aplicativo, feche essa janela e abra pelo Hub.",
                    "Abrir mesmo assim", "Cancelar");
            }
            await item.Execucao.IniciarServidor(item.App.Pasta, m.Comando!, endereco);
            return true;
        }
        catch (ErroHub) when (silencioso) { return false; } // o cartão continua desligado e o registro guarda o motivo
    }

    void AoParar(object? s, RoutedEventArgs e) => Item(s).Execucao.Parar();

    // ---- adicionar, configurar e remover ----

    async void AoAdicionarPasta(object? s, RoutedEventArgs e) => await Tentar(async () =>
    {
        var escolha = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Escolha a pasta do projeto" });
        if (escolha.FirstOrDefault()?.TryGetLocalPath() is not { } pasta) return;
        var arquivo = Path.Combine(pasta, Manifesto.NomeArquivo);
        Manifesto m;
        try { m = File.Exists(arquivo) ? Manifesto.Ler(arquivo) : Detector.Detectar(pasta); }
        catch (System.Text.Json.JsonException) { m = Detector.Detectar(pasta); }
        await Adicionar(pasta, m);
    });

    async void AoAdicionarLink(object? s, RoutedEventArgs e) =>
        // Links costumam pedir login, e o login da pessoa está no navegador dela.
        await Tentar(() => Adicionar(null, new Manifesto { Endereco = "https://", JanelaPropria = false }));

    async Task Adicionar(string? pasta, Manifesto m)
    {
        var salvou = await new JanelaConfigurar(m, pasta, novo: true, async editado =>
        {
            if (pasta is not null && editado.Tipo == TipoApp.Servidor && await Execucao.Responde(new Uri(editado.Endereco!)))
                throw new ErroHub($"{editado.Nome} parece estar aberto agora em {editado.Endereco}. Feche a janela dele antes, para a cópia levar os dados mais recentes.");
            await Task.Run(() => biblioteca.Adicionar(pasta, editado));
        }).ShowDialog<bool>(this);
        if (salvou) Recarregar();
    }

    async void AoConfigurar(object? s, RoutedEventArgs e) => await Configurar(Item(s));

    async Task Configurar(ItemApp item)
    {
        var salvou = await new JanelaConfigurar(item.App.Manifesto, item.App.Pasta, novo: false, editado =>
        {
            editado.Salvar(item.App.Pasta);
            return Task.CompletedTask;
        }).ShowDialog<bool>(this);
        if (salvou) Recarregar();
    }

    async void AoRemover(object? s, RoutedEventArgs e)
    {
        var item = Item(s);
        if (!await Mensagem.Perguntar(this, $"Remover {item.Nome}?",
                "A pasta dele no Hub vai para a Lixeira, junto com os dados salvos nela.", "Remover", "Cancelar")) return;
        await Tentar(async () =>
        {
            item.Execucao.Parar();
            await Task.Run(() => biblioteca.Remover(item.App.Pasta));
            Recarregar();
        });
    }

    async void AoVerLog(object? s, RoutedEventArgs e)
    {
        var item = Item(s);
        var texto = item.Execucao.LerLog();
        await Mensagem.Mostrar(this, $"Registro de {item.Nome}", texto.Length > 0 ? texto : "Nada registrado ainda.", tecnico: true);
    }

    async void AoAbrirPasta(object? s, RoutedEventArgs e) => await Tentar(() => { Sistema.AbrirPasta(Item(s).App.Pasta); return Task.CompletedTask; });
    async void AoAbrirPastaApps(object? s, RoutedEventArgs e) => await Tentar(() => { Sistema.AbrirPasta(biblioteca.PastaApps); return Task.CompletedTask; });

    // ---- Hub ----

    void AoAbrirOpcoes(object? s, EventArgs e) => ItemWindows.IsChecked = Sistema.IniciaComWindows;
    void AoTrocarInicio(object? s, RoutedEventArgs e) => Sistema.IniciaComWindows = !Sistema.IniciaComWindows;
    void AoSair(object? s, RoutedEventArgs e) => ((App)Application.Current!).Sair();

    public void Encerrar()
    {
        encerrando = true;
        foreach (var e in execucoes.Values.Where(e => e.EhServidor)) e.Parar();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (encerrando) return;
        e.Cancel = true;
        var ligados = itens.Where(i => i.PodeParar).Select(i => i.Nome).ToList();
        if (ligados.Count == 0) { ((App)Application.Current!).Sair(); return; }

        Hide();
        var visto = Path.Combine(Sistema.PastaDados, "aviso-bandeja");
        if (File.Exists(visto)) return;
        Mensagem.MostrarSozinha("O Hub continua perto do relógio",
            $"Assim {string.Join(" e ", ligados)} continua funcionando. Para desligar tudo, clique com o botão direito no ícone do Hub e escolha Sair.");
        Directory.CreateDirectory(Sistema.PastaDados);
        File.WriteAllText(visto, "");
    }

    async Task Tentar(Func<Task> acao)
    {
        try { await acao(); }
        catch (ErroHub e) { await Mensagem.Mostrar(this, "Não deu certo", e.Message); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or OperationCanceledException)
        {
            await Mensagem.Mostrar(this, "Não deu certo", e.Message);
        }
    }
}
