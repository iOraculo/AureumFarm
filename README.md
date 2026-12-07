# AureumFarm

**Calculadora de Farm & Zeny/Hora standalone para Ragnarok Online (AureumRO)** — extraída como aplicativo desktop leve e independente em C# (.NET Framework 4.7.2, zero dependências NuGet).

## Recursos

- **Leitura Direta da Memória (Automática):** lê o Zeny diretamente do processo do Ragnarok Online (`ReadProcessMemory`), sem depender de resolução, posição de janela, `Alt+V` aberto ou janela em primeiro plano (funciona minimizado).
- **Auto-Detector de Zeny em 2 Passos:** localiza o endereço hexadecimal do Zeny em memória caso uma atualização do cliente altere o offset padrão (`-0x3AFC` a partir do endereço de HP do AureumRO).
- **OCR Nativo Offline (Secundário):** leitor de dígitos 3x integrado (sem Tesseract ou dependências externas), com seletor visual de região na tela, contraste automático (Otsu) e filtro anti-glitch.
- **Mini-HUD Flutuante (`TopMost`):** janela compacta arrastável exibindo Zeny/hora, lucro total e cronômetro sobre o jogo.
- **Pausa Automática em Cidades:** detecta o mapa atual em memória e pausa automaticamente o cronômetro ao entrar em cidades.
- **Loot Extra (`+ Loot`) & Zeny Manual:** soma valores estimados de cartas/itens (suporta sufixos `k`, `m`, `b`, como `500k` ou `2.5m`).
- **Histórico de Sessões & Exportação CSV:** salva até 250 sessões em JSON local (`AureumFarm/farm_sessions.json`) e exporta para CSV pronto para Excel/Sheets.
- **Tema Claro / Escuro (AureumRO) & Idioma PT-BR / EN-US:** com fonte embarcada Google Sans e persistência automática de preferências.

## Como Compilar e Testar (Windows)

Não é necessário instalar Visual Studio nem NuGet — o script `build.ps1` usa o compilador `csc.exe` nativo do .NET Framework no Windows:

```powershell
# Compilar AureumFarm.exe em bin\Release\
.\build.ps1

# Compilar e rodar os testes unitários
.\build.ps1 -RunTests
```

Você também pode abrir `AureumFarm.sln` no Visual Studio ou acompanhar os builds automáticos na aba **Actions** do GitHub.

## Configuração de Servidor (`supported_servers.json`)

Por padrão, o aplicativo já vem configurado para o **AureumRO**:

```json
[
  {
    "name": "AureumRO",
    "description": "AureumRO — O goldtimes que você sempre sonhou",
    "hpAddress": "0x015FF908",
    "nameAddress": "0x01602568",
    "statusOffset": "0x480",
    "zenyOffset": "-0x3AFC"
  }
]
```

> **Nota:** o manifesto (`app.manifest`) solicita elevação de administrador (`requireAdministrator`) para permitir a leitura de memória (`ReadProcessMemory`) em clientes protegidos/elevados.

## Estrutura do Projeto

- `Program.cs` — Ponto de entrada WinForms.
- `Forms/MainWindowForm.cs` — Janela principal standalone (seletor de processo RO, idioma PT/EN, tema Claro/Escuro).
- `Forms/AureumFarmForm.cs` — Monitor Ao Vivo, Histórico, Configurações de Leitura e Auto-Detector em 2 passos.
- `Forms/FarmMiniHudForm.cs` — Mini-HUD flutuante `TopMost`.
- `Forms/ScreenRegionSelectorForm.cs` — Overlay de seleção de região para OCR.
- `Model/GameClient.cs` & `Model/ProcessMemoryReader.cs` — Leitura de memória, detecção de mapa/cidade e scanner de Zeny.
- `Model/FarmSessionTracker.cs` — Cronômetro, filtro anti-glitch, cálculo de Zeny/h e persistência JSON/CSV (`FarmStore`).
- `Model/FarmDigitOcr.cs` — Engine OCR nativa em `System.Drawing`.
- `Utils/` — `ThemeManager`, `FontManager`, `LocalizationManager`, `ModernControls`, `Logger`.
- `Tests/AureumFarmSelfTests.cs` — Suíte de testes unitários standalone.

## Licença

MIT — veja [LICENSE](LICENSE).
