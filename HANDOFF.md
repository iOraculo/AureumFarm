# Handoff — AureumFarm (Standalone)

**Última atualização:** 2026-12-07  
**Repositório GitHub:** `https://github.com/iOraculo/AureumFarm` (Público)  
**Origem do código:** Extraído de `https://github.com/iOraculo/AureumAllTools` (versão `v3.2.3`, commit `6c87fd3`).  
**Preferência do usuário:** Responder **sempre em português (PT-BR)**.

---

## Estado Atual

O **AureumFarm** foi extraído do `AureumAllTools` e estruturado como aplicativo Windows desktop standalone em **C# / .NET Framework 4.7.2 (WinForms)** com **zero dependências externas/NuGet**.

### O que já está pronto e validado
- **Build standalone funcionando:** `.\build.ps1` gera `bin\Release\AureumFarm.exe` usando o `csc.exe` nativo do Windows (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`), com Google Sans embarcada, ícone e `app.manifest` (`requireAdministrator`).
- **Testes unitários passando (6/6):** `.\build.ps1 -RunTests` executa `Tests\AureumFarmSelfTests.cs`:
  - Parse de texto/sufixos de Zeny (`k`, `m`, `b`)
  - OCR sintético de bitmap
  - `FarmSessionTracker` (Zeny/hora, `+ Loot`, pausa manual, pausa automática na cidade, filtro anti-glitch)
  - `FarmStore` (persistência JSON de config/sessões e exportação CSV)
  - `GameClient` (normalização de mapas `.rsw`/`.gat`, detecção de cidades, parse de hex/offset assinado, scan Int32)
  - `LocalizationManager` (PT-BR / EN-US)
- **Janela host standalone (`Forms/MainWindowForm.cs`):**
  - Barra superior com seletor de processo do Ragnarok (`ComboBox`) + auto-anexação ao `AureumRO` + botão atualizar
  - Alternância de idioma (`PT` / `EN`) e tema (`Dark` / `Light` AureumRO) persistidos em `AureumFarm/farm_config.json`
- **CI configurado:** `.github/workflows/build.yml` compila, executa os testes e publica `AureumFarm.exe` como artefato.

### Endereços de Memória Padrão (`supported_servers.json`)
- Processo: `AureumRO`
- `hpAddress`: `0x015FF908`
- `nameAddress`: `0x01602568`
- `zenyOffset`: `-0x3AFC` (endereço efetivo padrão: `0x015FBE0C`)

---

## Comandos Úteis

```powershell
# Compilar Release
powershell -ExecutionPolicy Bypass -File .\build.ps1

# Compilar e rodar testes
powershell -ExecutionPolicy Bypass -File .\build.ps1 -RunTests
```

---

## Pendências / Próximos Passos Sugeridos
1. **Sincronizar com o GitHub:** O repositório `iOraculo/AureumFarm` já foi criado vazio no GitHub. Como `git` não estava instalado no ambiente durante a extração, basta enviar os arquivos via Git (`git init`, `git remote add origin https://github.com/iOraculo/AureumFarm.git`, `git push -u origin main`) ou GitHub Desktop.
2. **Validar em jogo (AureumRO):** Executar `bin\Release\AureumFarm.exe` como administrador com o cliente do AureumRO aberto para validar leitura ao vivo de Zeny, nome do personagem, mapa e Mini-HUD.
3. **Evoluções futuras opcionais:**
   - Adicionar suporte a múltiplas abas/contas simultâneas de farm
   - Criar release v1.0.0 no GitHub com o `AureumFarm.exe` compilado
   - Adicionar gráfico simples de evolução de Zeny/hora no histórico
