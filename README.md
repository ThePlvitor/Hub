# Hub

Um lugar só para abrir os seus aplicativos. Cada projeto vira um cartão, e o Hub liga o que for preciso e mostra a tela, sem procurar pasta nem deixar janela preta aberta.

Programa nativo para Windows 10 e 11 (64 bits), feito em C# com [Avalonia](https://avaloniaui.net).

## Instalar

Abra o `Instalar-Hub.exe` e escolha a pasta. A sugestão é `D:\Programas\Hub` quando existe um disco D:, ou a pasta de programas do usuário quando não existe. Não pede administrador.

O instalador não tem assinatura digital, então o Windows pode mostrar "O Windows protegeu o computador". Clique em **Mais informações** e depois em **Executar assim mesmo**.

Para atualizar, rode o instalador novo por cima. Os aplicativos e os dados ficam. Ao desinstalar, a pasta `Apps` também fica.

## Pastas

```
Hub\
  Hub.exe
  Apps\        uma pasta para cada aplicativo
  Dados\logs\  o que cada servidor escreveu na última vez
```

## Adicionar um aplicativo

- **Adicionar > Pasta do computador** copia o projeto para `Apps`, incluindo os dados dele. A pasta original não muda.
- **Adicionar > Link da internet** cria um cartão para um site.
- Também dá para colocar a pasta direto em `Apps` pelo Explorador.

O Hub descobre sozinho como abrir projetos Node (`package.json`), programas `.exe`, `iniciar.bat`, Python (`main.py` ou `app.py`) e páginas `index.html`. O que ele errar se corrige em **Configurar**.

## hub.json

A configuração fica em `hub.json`, na pasta do aplicativo. Um projeto que já traz esse arquivo é adicionado pronto.

```json
{
  "nome": "Jornada",
  "descricao": "Agenda pessoal",
  "icone": "public/icon-512.png",
  "comando": "node server.js",
  "endereco": "http://localhost:3210",
  "janelaPropria": true,
  "iniciarComHub": false
}
```

| Preenchido | O que o Hub faz |
| --- | --- |
| `comando` e `endereco` | liga o servidor escondido, espera responder e abre o endereço |
| só `comando` | abre o programa |
| só `endereco` | abre o link ou o arquivo `.html` |

`icone` aceita PNG, JPG e ICO.

## Desenvolver

Precisa do .NET SDK 10. Para gerar o instalador, também do NSIS.

```bash
dotnet test testes
HUB_DIR=/tmp/hub dotnet run --project src
./gerar.sh
```
