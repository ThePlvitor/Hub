using System.Net;
using System.Net.Sockets;
using Hub.Nucleo;

public sealed class Testes : IDisposable
{
    readonly string temp = Directory.CreateTempSubdirectory("hub-teste").FullName;
    public void Dispose() => Directory.Delete(temp, true);

    string Projeto(string nome, params (string Arquivo, string Texto)[] arquivos)
    {
        var pasta = Path.Combine(temp, nome);
        Directory.CreateDirectory(pasta);
        foreach (var (a, t) in arquivos)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(pasta, a))!);
            File.WriteAllText(Path.Combine(pasta, a), t);
        }
        return pasta;
    }

    static int PortaLivre()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var p = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return p;
    }

    [Fact]
    public void Detecta_servidor_node_com_porta_e_icone()
    {
        var m = Detector.Detectar(Projeto("agenda",
            ("package.json", """{"description":"Agenda","scripts":{"start":"node server.js"}}"""),
            ("server.js", "const PORT = Number(process.env.PORT || 3210);"), ("public/icon-512.png", "")));
        Assert.Equal(("Agenda", "Agenda", "node server.js", "http://localhost:3210", "public/icon-512.png", TipoApp.Servidor),
            (m.Nome, m.Descricao, m.Comando, m.Endereco, m.Icone, m.Tipo));
    }

    [Fact]
    public void Detecta_porta_no_bat_vite_pagina_programa_e_python()
    {
        Assert.Equal("http://localhost:8123", Detector.Detectar(Projeto("a",
            ("package.json", """{"scripts":{"start":"next start"}}"""), ("iniciar.bat", "start http://localhost:8123"))).Endereco);
        var vite = Detector.Detectar(Projeto("b", ("package.json", """{"scripts":{"dev":"vite"}}""")));
        Assert.Equal(("npm run dev", "http://localhost:5173"), (vite.Comando, vite.Endereco));
        Assert.Equal(TipoApp.Pagina, Detector.Detectar(Projeto("c", ("index.html", ""))).Tipo);
        Assert.Equal("\"Meu App.exe\"", Detector.Detectar(Projeto("Meu App", ("Meu App.exe", ""), ("outro.exe", ""))).Comando);
        Assert.Equal("python main.py", Detector.Detectar(Projeto("d", ("main.py", ""))).Comando);
        Assert.Equal(TipoApp.Incompleto, Detector.Detectar(Projeto("e", ("package.json", "{quebrado"))).Tipo);
    }

    [Fact]
    public void Adiciona_copia_com_dados_e_nao_mexe_na_origem()
    {
        var b = new Biblioteca(Path.Combine(temp, "hub"));
        var origem = Projeto("p", ("index.html", "oi"), ("data/db.json", "{}"));
        b.Adicionar(origem, new Manifesto { Nome = "Diário: ação", Endereco = "index.html" });
        var app = Assert.Single(b.Listar());
        Assert.Equal("Diário: ação", app.Manifesto.Nome);
        Assert.Equal("Diário  ação", app.Id);
        Assert.True(File.Exists(Path.Combine(app.Pasta, "data/db.json")));
        Assert.False(File.Exists(Path.Combine(origem, "hub.json")));
        Assert.Throws<ErroHub>(() => b.Adicionar(origem, new Manifesto { Nome = "Diário: ação", Endereco = "index.html" }));
        b.Remover(app.Pasta);
        Assert.Empty(b.Listar());
        Assert.True(Directory.Exists(origem));
    }

    [Fact]
    public void Recusa_pasta_que_contem_o_hub_e_remover_fora_de_Apps()
    {
        var b = new Biblioteca(Path.Combine(temp, "hub"));
        Assert.Throws<ErroHub>(() => b.Adicionar(temp, new Manifesto { Nome = "x", Endereco = "i.html" }));
        Assert.Throws<ErroHub>(() => b.Remover(temp));
        Assert.Empty(Directory.EnumerateFileSystemEntries(b.PastaApps));
    }

    [Fact]
    public void Hub_json_quebrado_vira_aviso_no_cartao()
    {
        var b = new Biblioteca(temp);
        Projeto("Apps/ruim", ("hub.json", "{"));
        Assert.NotNull(Assert.Single(b.Listar()).Erro);
    }

    [Theory]
    [InlineData("CON", "App CON")]
    [InlineData("../..", "Aplicativo")]
    [InlineData("a/b.", "a b")]
    public void Nome_de_pasta_seguro(string nome, string esperado) => Assert.Equal(esperado, Biblioteca.NomeDePasta(nome).TrimStart());

    [Fact]
    public void Separa_comando_com_aspas()
    {
        Assert.Equal(("Meu App.exe", "-x 1"), Execucao.Separar("\"Meu App.exe\" -x 1"));
        Assert.Equal(("node", "server.js"), Execucao.Separar("node server.js"));
    }

    [Fact]
    public async Task Liga_registra_e_desliga_um_servidor()
    {
        var porta = PortaLivre();
        var pasta = Projeto("s", ("s.js", $"require('http').createServer((q,r)=>r.end('ok')).listen({porta},()=>console.log('no ar é'))"));
        var url = new Uri($"http://localhost:{porta}");
        var e = new Execucao("s", Path.Combine(temp, "logs"));
        await e.IniciarServidor(pasta, "node s.js", url);
        Assert.Equal(Estado.Rodando, e.Estado);
        await Task.Delay(200);
        Assert.Contains("no ar é", e.LerLog());
        e.Parar();
        Assert.Equal(Estado.Parado, e.Estado);
        Assert.False(await Execucao.Responde(url));
        await e.IniciarServidor(pasta, "node s.js", url);
        e.Parar();
    }

    [Fact]
    public async Task Servidor_que_quebra_mostra_o_motivo()
    {
        var pasta = Projeto("q", ("q.js", "throw new Error('faltou algo')"));
        var e = new Execucao("q", Path.Combine(temp, "logs"));
        var erro = await Assert.ThrowsAsync<ErroHub>(() => e.IniciarServidor(pasta, "node q.js", new Uri($"http://localhost:{PortaLivre()}")));
        Assert.Contains("faltou algo", erro.Message);
        Assert.Equal(Estado.Parado, e.Estado);
        Assert.Contains("nao-existe", (await Assert.ThrowsAsync<ErroHub>(() => e.IniciarServidor(pasta, "nao-existe", new Uri("http://localhost:1")))).Message);
    }
}
