# GWCD — Generic Water Cooler Display

Substituto leve do `WebBrowserV22Port2020.exe` para a tela redonda de 480×480 do water cooler
(USB `2A55:9990`, "QTKeJi SmatCool").

> O código, os executáveis e a instalação usam o nome GWCD. Só a pasta de dados mantém o nome antigo,
> `%LOCALAPPDATA%\CoolerLCD\`, para não precisar migrar a biblioteca de quem já usa.

| | Programa original | GWCD |
|---|---|---|
| Em segundo plano | navegador Chromium (Miniblink) + FFmpeg + AIDA64 | `GWCDPlayer.exe` nativo, 2 MB |
| Trabalho por quadro | renderizar página/vídeo, capturar, codificar JPEG | ler JPEG pronto do disco e enviar |
| Medido tocando um GIF | — | ~0,01% de CPU, 4 MB de RAM privada, 2 threads |

## Como usar

Abra **GWCD** no Menu Iniciar.

- **Adicionar:** arraste GIFs (ou PNG/JPG/BMP) para a janela ou clique em **+ Adicionar GIF**.
  O arquivo é convertido uma vez e já vai para a tela.
- **Trocar:** clique numa miniatura. **Remover:** botão **×** no canto da miniatura (ou botão direito → Remover).
- **⚙ Configurações** (botão no cabeçalho; abrem no lugar da biblioteca, com Salvar e Voltar; Voltar descarta o que não foi salvo):
  - **Rotação** (se a tela estiver montada girada), **enquadramento** (preencher ou mostrar inteira) e
    **qualidade da imagem** (JPEG de 60 a 95; mais alta fica mais nítida, mas cada quadro é maior).
    Mudar qualquer um dos três reconverte a biblioteca.
  - **Idioma:** português, inglês ou espanhol. O padrão, **Automático**, segue o idioma do Windows
    (qualquer outro idioma vira inglês). Vale para a janela, o ícone da bandeja e as mensagens; ao
    salvar, a janela reabre no idioma novo.
  - **Ao fechar a janela:** continuar tocando na bandeja (padrão) ou parar a tela e sair.
  - **Tocar ao ligar o PC** (entrada `GWCD` em `HKCU\...\CurrentVersion\Run`; a entrada `CoolerLCD`
    de versões antigas é trocada sozinha).

Por padrão, fechar a janela (botão **X**) manda o GWCD para a Área de Notificação: a janela sai da
memória e fica só o player, que continua tocando sozinho. Passe o mouse no ícone para ver o estado;
clique para abrir a janela de novo; botão direito → **Parar a tela e sair** encerra tudo.

## Arquitetura

```
GWCD.exe (janela, WinForms)                  GWCDPlayer.exe (nativo, só ícone na bandeja)
  importa GIF → JPEG 480x480 (GDI+)            lê settings.json e anim.lcdanim
  grava %LOCALAPPDATA%\CoolerLCD\  ───────►    envia quadro por WinUSB, espera, repete
  sinaliza evento "GWCD.Reload"                reconecta sozinho; escreve status.txt
```

- `src/Gwcd.Core`: protocolo USB, acesso WinUSB (sem libusb), formato `.lcdanim`,
  configurações, o laço do player (`PlayerEngine`) e os textos de cada idioma
  (`Localization/Texts.*.cs`: C# puro, sem `.resx`, para funcionar no player Native AOT; um texto
  sem tradução é erro de compilação).
- `src/Gwcd.Player`: executável do player (Native AOT, EcoQoS, prioridade abaixo do normal).
- `src/Gwcd.Manager`: janela, importador de imagens e biblioteca.
- `tests/Gwcd.Tests`: testes xUnit com uma tela simulada.
- `re-tools/`: scripts de engenharia reversa (disassembler, captura com Frida, envio de teste).

Dados: `%LOCALAPPDATA%\CoolerLCD\` (`settings.json`, `status.txt`, `library\{id}\`).

## Protocolo da tela

Obtido por engenharia reversa do programa original e confirmado capturando o tráfego dele com Frida.
O formato imita o USB Mass Storage (Bulk-Only): CBW de 31 bytes → dados → CSW de 13 bytes.
Endpoints: OUT `0x01`, IN `0x81`. Driver: WinUSB, instalado automaticamente pelo Windows (a tela traz descritores MS OS que pedem o `winusb.inf` nativo; não precisa de Zadig).

| Comando | CDB | Dados |
|---|---|---|
| Consultar tamanho | `CD 00 00 00 00 03` | IN 5 bytes: largura, altura (u16 LE), `FF` |
| Desenhar quadro | `CD 00 00 00 00 06 30 00 00 00 00 (W-1) (H-1)` | OUT: JPEG |
| Desligar tela | `CD 00 00 00 00 04 xx` | — (não usado) |
| Mover imagem | `FE D1 x y` | — (não usado) |
| Gravar flash | `FB D8` / `FB D9` / `FB DA` | **nunca usar**: pode estragar o firmware |

Comportamentos do firmware que custaram caro descobrir:

1. **Esperar 1 s depois da consulta** antes do primeiro quadro. Sem isso o firmware dessincroniza,
   passa a interpretar o JPEG como comandos e só volta tirando a energia da tela.
2. **A tela mostra o quadro anterior ao último recebido.** Uma imagem parada precisa ser reenviada
   (o player reenvia a cada 1 s).
3. O JPEG que a tela aceitou com certeza é o do GDI+ (baseline, 4:2:0), o mesmo usado aqui.

## Compilar e testar

```powershell
dotnet test Gwcd.slnx

# Publicar (o link nativo precisa do vswhere no PATH)
$env:PATH = "C:\Program Files (x86)\Microsoft Visual Studio\Installer;" + $env:PATH
dotnet publish src/Gwcd.Player  -c Release -r win-x64 -o "$env:LOCALAPPDATA\Programs\GWCD"
dotnet publish src/Gwcd.Manager -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o "$env:LOCALAPPDATA\Programs\GWCD"
```

Antes de publicar, feche o player (ou chame a janela e pare a animação) para o executável não estar em uso.

## Limitações

- Sem modo de sensores (temperatura/uso de CPU do AIDA64) e sem MP4: só GIF e imagens.
- O programa original e o GWCD não podem usar a tela ao mesmo tempo. O atalho antigo de
  inicialização foi movido para `backup-inicializacao/`.

## Licença

[GPL-3.0-or-later](LICENSE). Você pode usar, estudar, modificar e redistribuir o GWCD, mas quem
distribuir uma versão modificada, ou um programa que incorpore este código, tem de publicar o
código-fonte sob a mesma licença.
