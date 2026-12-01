[English](README.md) | Português

# Garmin OBS

App Windows x64 que lê a frequência cardíaca de um Garmin por Bluetooth LE e publica um overlay local para o OBS. A janela principal controla a captura. O OBS consome a página servida em loopback. Sessões reais vão para um SQLite ao lado do executável.

## Capturas de tela

![Janela principal do Garmin OBS com os controles de captura e a URL da fonte do OBS](doc/screenshots/main-window.png)

![Overlay de frequência cardíaca em modo demonstração](doc/screenshots/overlay-demo.png)

![Histórico de sessões com estatísticas e leituras individuais](doc/screenshots/session-history.png)

## Compatibilidade de relógios

O Garmin OBS requer um PC com Windows e Bluetooth Low Energy (BLE) e um relógio Garmin que transmita a frequência cardíaca por BLE usando o serviço padrão de frequência cardíaca. Relógios que transmitem apenas por ANT+ são incompatíveis.

- **Verificado com o Garmin OBS:** Garmin Forerunner 165.
- **Exemplos com transmissão de frequência cardíaca por BLE segundo a Garmin:** Forerunner 55, 255, 265 e 965, fēnix 7 e 8, Venu 2 e 3 e Instinct 2 e 3. A compatibilidade com o Garmin OBS ainda precisa ser verificada nesses modelos.

Ative **Transmitir frequência cardíaca** no relógio antes de conectar. Consulte a [lista oficial de relógios que transmitem frequência cardíaca por Bluetooth](https://support.garmin.com/pt-BR/?faq=Zj1947s6pqAHzBCAhLhrC9).

## Tecnologias

Não há `.csproj` nem NuGet. `Compilar.ps1` chama o `csc.exe` do .NET Framework 4 em `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`, com `/target:winexe /optimize+ /platform:x64`.

| Peça | Onde |
| --- | --- |
| C# / Windows Forms | `src\*.cs` |
| WinRT Bluetooth LE | `Windows.Devices.winmd`, `Windows.Foundation.winmd`, `Windows.Storage.winmd` em `%WINDIR%\System32\WinMetadata`; `System.Runtime` e `System.Runtime.InteropServices.WindowsRuntime` no GAC |
| GATT Heart Rate | serviço `0000180d-0000-1000-8000-00805f9b34fb`, medida `00002a37-0000-1000-8000-00805f9b34fb` (`src\GarminReader.cs`) |
| JSON | `System.Web.Extensions.dll` (`JavaScriptSerializer`) |
| SQLite | `winsqlite3.dll` (`src\Sqlite.cs`) |
| Overlay | `src\overlay.html` embutido como recurso `overlay.html` |
| HTTP | `TcpListener` em `IPAddress.Loopback`, porta `17865` (`src\OverlayServer.cs`) |

O nome anunciado entra se contiver `Garmin` ou `Forerunner`, ou se começar com `FR165` / `FR 165`. Sem nome, um anúncio conectável com o serviço de frequência cardíaca também é candidato.

## Compilar

Na pasta do repositório, no PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Compilar.ps1
```

O script termina com o exit code do `csc`. A saída é `GarminOBS.exe` na mesma pasta. O único recurso embutido é `src\overlay.html`.

O script exige o compilador x64 do .NET Framework 4, os três `.winmd` acima e os assemblies WinRT no GAC. Em execução o processo carrega `winsqlite3.dll` do Windows.

## Executar

```powershell
.\GarminOBS.exe
```

Sem argumentos abre a janela. Se a porta `17865` não subir, um `MessageBox` avisa e o processo encerra sem abrir o formulário. Se o SQLite não abrir, outro `MessageBox` mostra `HistoryStore.DefaultPath`; a janela abre mesmo assim, o botão **Histórico** fica desabilitado e o rodapé mostra `Histórico indisponível`.

As flags abaixo não abrem a interface. São tratadas em `SelfTestRunner.TryHandle` antes de `Application.EnableVisualStyles`.

## Idioma

A janela principal, a janela de histórico, os dois diálogos de abertura e a página do overlay usam um idioma: português ou inglês. `InterfaceText` (`src\InterfaceText.cs`) é o dono desses textos. Na abertura ele lê `language.txt` na pasta do executável (`AppDomain.CurrentDomain.BaseDirectory`, a mesma pasta de `historico.sqlite3`, fora do banco). O arquivo é `pt` ou `en`. Se não existe, não pode ser lido, ou tem outro texto, o idioma segue `CultureInfo.CurrentUICulture`: nome que começa com `pt` seleciona português; qualquer outra cultura seleciona inglês. **PT** e **EN** na janela principal aplicam a escolha na hora, atualizam a janela de histórico se ela estiver aberta e regravam `language.txt`. A janela de histórico não é modal, para esse controle continuar acessível. Falha ao gravar mantém a escolha em memória e não mostra diálogo. O próximo `GET /overlay` preenche o único template `overlay.html` a partir do catálogo. Os nomes de botão e as frases de status citados adiante neste arquivo são a interface em português. Campos JSON, cabeçalho do CSV, flags, nomes de arquivo e a URL não mudam com o idioma.

## Como usar

1. Extraia o ZIP, se recebeu o pacote, e abra `GarminOBS.exe`.
2. No Garmin, inicie a transmissão de frequência cardíaca.
3. Clique em **Conectar Garmin**. **Demonstração** usa BPM simulado (`94 + round(32 * sin(passo / 13))`, uma amostra por segundo) e não grava histórico.
4. No OBS, adicione uma fonte **Navegador**. Deixe **Arquivo local** desmarcado e cole `http://127.0.0.1:17865/overlay`.
5. Deixe o Garmin OBS aberto durante a gravação ou a transmissão.

A URL também está no campo somente leitura da janela. **Copiar** manda essa URL para a área de transferência. **Prévia** abre a mesma URL no navegador padrão. **Parar** encerra a captura. Fechar a janela também para.

Tamanhos sugeridos para a fonte do OBS, não são constantes do app: **380 × 160** no canto e **760 × 240** numa faixa. O CSS troca de layout em `max-aspect-ratio: 5/2` (`src\overlay.html`). Abaixo dessa proporção o BPM fica acima do gráfico e as estatísticas ocupam a largura toda. Acima, o BPM fica ao lado do gráfico.

Rotas do servidor, só `GET`:

| Rota | Resposta |
| --- | --- |
| `/` e `/overlay` | `text/html` do recurso `overlay.html` |
| `/state` | `application/json`: `bpm`, `min`, `avg`, `max`, `seconds`, `demo`, `status` |
| qualquer outra | `404` |
| método diferente de `GET` | `400` |

O fundo do overlay é `background: transparent`. A página pede `/state` a cada 250 ms. O traçado é ilustrativo: buffer de 817 amostras a 96 Hz, cerca de 8,5 s (`817 / 96`). A cor interpola entre 65, 85, 105 e 125 BPM (verde-menta, azul, âmbar, coral). BPM mais alto junta os picos (período `60/bpm`) e deixa eles mais altos (`bpm/60`, com teto dentro do gráfico). A largura do QRS fica em cerca de 90 ms; a linha de base entre os complexos ocupa o resto do período. Amostras já gravadas no buffer não são redesenhadas.

Mínimo e máximo consideram toda leitura da sessão. A média usa no máximo uma amostra por segundo e arredonda `soma / contagem` com `MidpointRounding.AwayFromZero`. O tempo começa na primeira leitura. Sem leitura nova por 6,5 s o status vai para `reconnecting` e o BPM some da tela; mínimo, máximo, média e tempo permanecem. **Parar** ou iniciar outra sessão zera esses valores. O modo demonstração não cria sessão no banco.

Textos de status na janela: parado, buscando, conectando, ao vivo, demonstração, reconectando, Bluetooth indisponível, falha na captura.

## Histórico local

**Conectar Garmin** grava a sessão no primeiro BPM. Reconexão continua na mesma sessão. **Parar**, outra sessão ou fechar o app encerra. **Demonstração** não grava.

**Histórico** filtra por data, contexto ou dispositivo. A grade mostra início, contexto, duração, mínimo, média, máximo, quantidade de leituras, situação (`Em curso`, `Encerrada`, `Interrompida`) e dispositivo. A lista de baixo mostra as últimas 500 leituras. O CSV leva todas.

O contexto aceita até 120 caracteres. **Salvar contexto** grava. **Exportar sessão em CSV** pede o caminho; o nome sugerido é `garmin-yyyy-MM-dd-HHmmss.csv`. Colunas, separadas por `;`:

`sessao;dispositivo;contexto;data_hora_local;data_hora_utc;fuso_minutos;tempo_sessao_ms;bpm;incluido_na_media`

O arquivo é `historico.sqlite3`, na pasta de `GarminOBS.exe` (`AppDomain.CurrentDomain.BaseDirectory`). Se esse arquivo ainda não existe e houver `%LOCALAPPDATA%\GarminOBS\historico.sqlite3`, a primeira abertura copia o legado para a pasta do executável. Se o banco portátil já existe, ele é o usado. **Abrir pasta do banco** abre essa pasta no Explorador. Feche o app antes de copiar o banco. Banco e CSV ficam na máquina.

- `sessions`: início e fim em UTC (ms), fuso local em minutos, duração, dispositivo, contexto, status `open` / `closed` / `recovered`.
- `readings`: BPM, instante UTC em ms, fuso em minutos, tempo decorrido na sessão, flag `in_average`.

Sessão que ficou `open` reabre como `recovered`. Leituras que nunca foram persistidas não entram no histórico.

## Flags

Nenhuma outra flag é lida. Demonstração e Bluetooth são botões, não argumentos.

| Flag | Efeito | Código de saída |
| --- | --- | --- |
| `--self-test` | Vale em qualquer posição dos argumentos. Monta `Session` e `OverlayServer` sem chamar `Start` e sem abrir a janela. Confere agregados da sessão, `GET /state`, `GET /overlay` e `404` em `/missing`. | `0` passou, `1` falhou. Exceção não é capturada aqui. |
| `--history-self-test <arquivo.sqlite3>` | Exige exatamente dois argumentos, flag na frente. Grava e relê sessões, média, sessão `recovered` e CSV nesse caminho. | `0` passou, `1` falhou, `2` exceção. No `2`, grava `<arquivo.sqlite3>.error.txt`. |
| `--portable-self-test <pasta>` | Exige exatamente dois argumentos, flag na frente. Cria `legado.sqlite3` e `historico.sqlite3` nessa pasta e confere a cópia do banco legado com WAL. | `0` passou, `1` falhou, `2` exceção. No `2`, grava `<pasta>.error.txt`. |

```powershell
.\GarminOBS.exe --self-test
.\GarminOBS.exe --history-self-test C:\temp\historico-teste.sqlite3
.\GarminOBS.exe --portable-self-test C:\temp\garmin-portable
```

## Ícones

Não há `.ico` nem `.png` no repositório. `Compilar.ps1` não passa `/win32icon`. `MainForm` e `HistoryForm` não definem `Icon` nem `NotifyIcon`. O ponto de conexão do overlay é um círculo CSS (`.status i` em `src\overlay.html`), não um arquivo de imagem. `MessageBoxIcon.Error` e `MessageBoxIcon.Warning` em `Program.cs` são os glifos padrão do `MessageBox` do Windows Forms.
