using System;
using System.Collections.Generic;
using System.Globalization;

namespace AureumFarm.Utils
{
    public static class LocalizationManager
    {
        public const string LANG_PT_BR = "pt-BR";
        public const string LANG_EN_US = "en-US";

        private static string currentLanguage = LANG_PT_BR;

        public static string CurrentLanguage
        {
            get { return currentLanguage; }
        }

        public static bool IsPortuguese
        {
            get { return string.Equals(currentLanguage, LANG_PT_BR, StringComparison.OrdinalIgnoreCase); }
        }

        public static void SetLanguage(string lang)
        {
            currentLanguage = string.Equals(lang, LANG_EN_US, StringComparison.OrdinalIgnoreCase)
                ? LANG_EN_US
                : LANG_PT_BR;
        }

        public static string T(string key, params object[] args)
        {
            Dictionary<string, string> dict = IsPortuguese ? PtBr : EnUs;
            string template;
            if (!dict.TryGetValue(key, out template))
            {
                if (!PtBr.TryGetValue(key, out template))
                {
                    return key;
                }
            }

            if (args == null || args.Length == 0)
            {
                return template;
            }

            try
            {
                return string.Format(CultureInfo.InvariantCulture, template, args);
            }
            catch
            {
                return template;
            }
        }

        private static readonly Dictionary<string, string> PtBr = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "app.title", "AureumFarm — Calculadora de Zeny/Hora" },
            { "app.process_label", "Cliente RO:" },
            { "app.no_process", "Nenhum processo RO detectado" },
            { "app.refresh_processes", "Atualizar lista de processos do Ragnarok" },
            { "app.toggle_theme", "Alternar Tema Claro / Escuro" },
            { "app.toggle_lang", "Alternar Idioma (PT-BR / EN-US)" },
            { "title.warning", "Aviso" },
            { "title.error", "Erro" },
            { "title.no", "Não" },
            { "title.close", "Fechar" },
            { "aureum_farm.sub_monitor", "Monitor Ao Vivo" },
            { "aureum_farm.sub_history", "Histórico ({0})" },
            { "aureum_farm.mini_hud", "Mini-HUD" },
            { "aureum_farm.save_session", "Salvar Sessão" },
            { "aureum_farm.select_region", "Selecionar Área" },
            { "aureum_farm.selector_hint", "Arraste um retângulo sobre os dígitos do Zeny (ESC para cancelar)" },
            { "aureum_farm.start", "Iniciar" },
            { "aureum_farm.stop", "Parar" },
            { "aureum_farm.pause", "Pausar" },
            { "aureum_farm.resume", "Retomar" },
            { "aureum_farm.reset", "Resetar" },
            { "aureum_farm.add_loot", "+ Loot" },
            { "aureum_farm.manual_zeny", "Zeny Manual" },
            { "aureum_farm.preset_1080p", "Padrão 1080p" },
            { "aureum_farm.relative_client", "Coordenadas relativas à janela do RO" },
            { "aureum_farm.threshold", "Contraste:" },
            { "aureum_farm.auto_threshold", "Auto" },
            { "aureum_farm.invert_ocr", "Texto claro" },
            { "aureum_farm.interval_s", "Intervalo (s):" },
            { "aureum_farm.pause_in_town", "Pausar na cidade" },
            { "aureum_farm.test_capture", "Testar Leitura" },
            { "aureum_farm.badge_stopped", "PARADO" },
            { "aureum_farm.badge_running", "CONTANDO" },
            { "aureum_farm.badge_paused", "PAUSADO" },
            { "aureum_farm.badge_town", "CIDADE (PAUSA)" },
            { "aureum_farm.sub_stats_clean", "Lucro: {0} z   |   Loot extra: {1} z   |   Mapa: {2}" },
            { "aureum_farm.zeny_caption", "ZENY ATUAL" },
            { "aureum_farm.configure_reading", "Configurar leitura" },
            { "aureum_farm.waiting_game", "Aguardando cliente..." },
            { "aureum_farm.map_label", "Mapa: {0}" },
            { "aureum_farm.status_ocr_ready", "Modo OCR da tela ativo" },
            { "aureum_farm.status_auto_ready", "Leitura automática da memória ativa" },
            { "aureum_farm.status_auto_waiting", "Selecione o jogo na barra superior" },
            { "aureum_farm.session_delta", "Início: {0} z   •   Ganho: {1} z" },
            { "aureum_farm.session_delta_idle", "Clique em Iniciar para cronometrar seu farm" },
            { "aureum_farm.adv_title", "AureumFarm — Configurações de Leitura" },
            { "aureum_farm.mem_custom_tag", "Personalizado" },
            { "aureum_farm.mem_auto_tag", "Padrão Automático" },
            { "aureum_farm.adv_auto_reset", "Padrão Auto" },
            { "aureum_farm.adv_detect_hint", "Este endereço já vem configurado automaticamente para o AureumRO. Use Detectar Zeny apenas se uma atualização do cliente mudar a memória." },
            { "aureum_farm.hud_details", "Lucro: {0} z  |  {1}" },
            { "aureum_farm.status_glitch", "Pico suspeito ({0} z) retido pelo filtro anti-glitch (aguardando confirmação)." },
            { "aureum_farm.status_no_digits", "Nenhum dígito reconhecido. Ajuste X/Y/L/A ou clique em 'Selecionar Área'." },
            { "aureum_farm.status_error", "Erro na captura: {0}" },
            { "aureum_farm.status_reset", "Sessão zerada mantendo o Zeny atual como base." },
            { "aureum_farm.status_manual", "Zeny atual ajustado manualmente para {0} z." },
            { "aureum_farm.status_saved", "Sessão salva no histórico de farm." },
            { "aureum_farm.nothing_to_save", "Inicie o contador ou adicione valores antes de salvar uma sessão." },
            { "aureum_farm.add_loot_title", "Adicionar Loot Extra (Zeny)" },
            { "aureum_farm.add_loot_prompt", "Valor estimado de cartas/itens (ex.: 500k, 2.5m ou 350000):" },
            { "aureum_farm.manual_zeny_title", "Definir Zeny Atual Manualmente" },
            { "aureum_farm.manual_zeny_prompt", "Informe seu Zeny atual (ex.: 1,250,000 ou 1.25m):" },
            { "aureum_farm.invalid_zeny", "Valor de Zeny inválido. Informe números ou sufixos como 500k / 2.5m." },
            { "aureum_farm.history_summary", "Sessões: {0}  |  Total acumulado: {1} z  |  Melhor: {2}" },
            { "aureum_farm.export_csv", "Exportar CSV" },
            { "aureum_farm.export_ok", "Histórico exportado para {0} com sucesso!" },
            { "aureum_farm.delete_session", "Excluir" },
            { "aureum_farm.clear_history", "Limpar Tudo" },
            { "aureum_farm.confirm_clear", "Deseja apagar todo o histórico de sessões do AureumFarm?" },
            { "aureum_farm.col_date", "Data" },
            { "aureum_farm.col_place", "Mapa / Char" },
            { "aureum_farm.col_duration", "Tempo" },
            { "aureum_farm.col_profit", "Lucro Total" },
            { "aureum_farm.col_rate", "Zeny / Hora" },
            { "aureum_farm.detect_memory", "Detectar Zeny" },
            { "aureum_farm.mode_memory", "Memória Direta (Automático)" },
            { "aureum_farm.mode_ocr", "OCR da Tela (Secundário)" },
            { "aureum_farm.mem_addr_label", "Endereço Hex:" },
            { "aureum_farm.mem_apply", "Aplicar" },
            { "aureum_farm.mem_copy", "Copiar" },
            { "aureum_farm.mem_note", "Lê o Zeny direto do processo do Ragnarok: funciona em qualquer resolução, com Alt+V fechado ou janela minimizada." },
            { "aureum_farm.invalid_hex", "Endereço hexadecimal inválido. Exemplo válido: 0x015FBE0C" },
            { "aureum_farm.addr_copied", "Endereço {0} copiado! Você pode adicioná-lo no supported_servers.json para uso permanente." },
            { "aureum_farm.detect_need_client", "Conecte o AureumFarm a uma janela do Ragnarok antes de usar o detector de memória." },
            { "aureum_farm.detect_title", "Detector Automático de Memória (Zeny)" },
            { "aureum_farm.detect_step1", "1. Informe seu Zeny EXATO atual no jogo e clique em Escanear:" },
            { "aureum_farm.detect_btn_scan", "1. Escanear" },
            { "aureum_farm.detect_step2", "2. Gaste ou ganhe 1z+ (compre/venda algo) e clique em Filtrar:" },
            { "aureum_farm.detect_btn_refine", "2. Filtrar" },
            { "aureum_farm.detect_hint_initial", "Conecte o cliente, digite o Zeny exato visível no Alt+V e clique em '1. Escanear'." },
            { "aureum_farm.detect_refresh", "Atualizar Valores" },
            { "aureum_farm.detect_use", "Usar Selecionado" },
            { "aureum_farm.detect_found_count", "Encontrados {0} endereços possíveis. Altere seu Zeny in-game e use o passo 2 para refinar." },
            { "aureum_farm.detect_found_exact", "1 endereço exato encontrado! Selecione-o e clique em 'Usar Selecionado'." },
            { "aureum_farm.mem_no_addr_short", "Sem endereço" },
            { "aureum_farm.mem_need_detect", "Informe o endereço ou clique em 'Detectar Zeny'." },
            { "aureum_farm.mem_read_fail", "Falha ao ler endereço {0}. Verifique se o servidor/cliente reiniciou e detecte novamente." },
            { "tooltip.aureum_farm_start", "Inicia ou para o cronômetro e a leitura automática de Zeny." },
            { "tooltip.aureum_farm_reset", "Zera o lucro e o tempo da sessão mantendo o Zeny atual como novo início." },
            { "tooltip.aureum_farm_settings", "Abre as configurações avançadas (Endereço Hex, Auto-Detector e modo OCR opcional)." },
            { "tooltip.aureum_farm_refresh", "Atualiza o saldo de Zeny e personagem agora." },
            { "tooltip.aureum_farm_loot", "Soma o valor estimado de cartas, drops ou itens vendidos ao lucro da sessão (aceita 500k, 2.5m)." },
            { "tooltip.aureum_farm_manual", "Permite atualizar o Zeny atual manualmente sem depender de captura de tela." },
            { "tooltip.aureum_farm_hud", "Abre um Mini-HUD flutuante compacto sobre o jogo mostrando Zeny/h e tempo." },
            { "tooltip.aureum_farm_town", "Pausa o tempo e as leituras automaticamente enquanto seu personagem estiver na cidade." }
        };

        private static readonly Dictionary<string, string> EnUs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "app.title", "AureumFarm — Zeny/Hour Farm Calculator" },
            { "app.process_label", "RO Client:" },
            { "app.no_process", "No RO process detected" },
            { "app.refresh_processes", "Refresh Ragnarok process list" },
            { "app.toggle_theme", "Toggle Light / Dark Theme" },
            { "app.toggle_lang", "Switch Language (PT-BR / EN-US)" },
            { "title.warning", "Warning" },
            { "title.error", "Error" },
            { "title.no", "No" },
            { "title.close", "Close" },
            { "aureum_farm.sub_monitor", "Live Monitor" },
            { "aureum_farm.sub_history", "History ({0})" },
            { "aureum_farm.mini_hud", "Mini-HUD" },
            { "aureum_farm.save_session", "Save Session" },
            { "aureum_farm.select_region", "Select Area" },
            { "aureum_farm.selector_hint", "Drag a rectangle over your Zeny digits on screen (ESC to cancel)" },
            { "aureum_farm.start", "Start" },
            { "aureum_farm.stop", "Stop" },
            { "aureum_farm.pause", "Pause" },
            { "aureum_farm.resume", "Resume" },
            { "aureum_farm.reset", "Reset" },
            { "aureum_farm.add_loot", "+ Loot" },
            { "aureum_farm.manual_zeny", "Manual Zeny" },
            { "aureum_farm.preset_1080p", "1080p Preset" },
            { "aureum_farm.relative_client", "Coordinates relative to RO client window" },
            { "aureum_farm.threshold", "Contrast:" },
            { "aureum_farm.auto_threshold", "Auto" },
            { "aureum_farm.invert_ocr", "Light text" },
            { "aureum_farm.interval_s", "Interval (s):" },
            { "aureum_farm.pause_in_town", "Pause in town" },
            { "aureum_farm.test_capture", "Test Read" },
            { "aureum_farm.badge_stopped", "STOPPED" },
            { "aureum_farm.badge_running", "TRACKING" },
            { "aureum_farm.badge_paused", "PAUSED" },
            { "aureum_farm.badge_town", "TOWN (PAUSED)" },
            { "aureum_farm.sub_stats_clean", "Profit: {0} z   |   Extra Loot: {1} z   |   Map: {2}" },
            { "aureum_farm.zeny_caption", "CURRENT ZENY" },
            { "aureum_farm.configure_reading", "Reading Settings" },
            { "aureum_farm.waiting_game", "Waiting for client..." },
            { "aureum_farm.map_label", "Map: {0}" },
            { "aureum_farm.status_ocr_ready", "Screen OCR mode active" },
            { "aureum_farm.status_auto_ready", "Automatic memory reading active" },
            { "aureum_farm.status_auto_waiting", "Select Ragnarok window in top bar" },
            { "aureum_farm.session_delta", "Start: {0} z   •   Gained: {1} z" },
            { "aureum_farm.session_delta_idle", "Click Start to time your farm session" },
            { "aureum_farm.adv_title", "AureumFarm — Reading Settings" },
            { "aureum_farm.mem_custom_tag", "Custom" },
            { "aureum_farm.mem_auto_tag", "Auto Default" },
            { "aureum_farm.adv_auto_reset", "Auto Default" },
            { "aureum_farm.adv_detect_hint", "The memory offset is preconfigured automatically for AureumRO. Only run Detect Zeny if a future client patch changes memory." },
            { "aureum_farm.hud_details", "Profit: {0} z  |  {1}" },
            { "aureum_farm.status_glitch", "Suspicious spike ({0} z) held by anti-glitch filter (awaiting confirmation)." },
            { "aureum_farm.status_no_digits", "No digits detected. Adjust X/Y/W/H or click 'Select Area'." },
            { "aureum_farm.status_error", "Capture error: {0}" },
            { "aureum_farm.status_reset", "Session reset while keeping current Zeny as baseline." },
            { "aureum_farm.status_manual", "Current Zeny manually updated to {0} z." },
            { "aureum_farm.status_saved", "Session saved to farm history." },
            { "aureum_farm.nothing_to_save", "Start tracking or add values before saving a session." },
            { "aureum_farm.add_loot_title", "Add Extra Loot Value (Zeny)" },
            { "aureum_farm.add_loot_prompt", "Estimated value of cards/items (e.g. 500k, 2.5m, or 350000):" },
            { "aureum_farm.manual_zeny_title", "Set Current Zeny Manually" },
            { "aureum_farm.manual_zeny_prompt", "Enter your current Zeny (e.g. 1,250,000 or 1.25m):" },
            { "aureum_farm.invalid_zeny", "Invalid Zeny amount. Enter digits or suffixes like 500k / 2.5m." },
            { "aureum_farm.history_summary", "Sessions: {0}  |  Total earned: {1} z  |  Best: {2}" },
            { "aureum_farm.export_csv", "Export CSV" },
            { "aureum_farm.export_ok", "History exported to {0} successfully!" },
            { "aureum_farm.delete_session", "Delete" },
            { "aureum_farm.clear_history", "Clear All" },
            { "aureum_farm.confirm_clear", "Are you sure you want to delete all AureumFarm history sessions?" },
            { "aureum_farm.col_date", "Date" },
            { "aureum_farm.col_place", "Map / Char" },
            { "aureum_farm.col_duration", "Time" },
            { "aureum_farm.col_profit", "Total Profit" },
            { "aureum_farm.col_rate", "Zeny / Hour" },
            { "aureum_farm.detect_memory", "Detect Zeny" },
            { "aureum_farm.mode_memory", "Direct Memory (Auto)" },
            { "aureum_farm.mode_ocr", "Screen OCR (Secondary)" },
            { "aureum_farm.mem_addr_label", "Hex Address:" },
            { "aureum_farm.mem_apply", "Apply" },
            { "aureum_farm.mem_copy", "Copy" },
            { "aureum_farm.mem_note", "Reads Zeny straight from the Ragnarok process: works at any resolution, with Alt+V closed or window minimized." },
            { "aureum_farm.invalid_hex", "Invalid hex address. Valid example: 0x015FBE0C" },
            { "aureum_farm.addr_copied", "Address {0} copied! You can also save it to supported_servers.json." },
            { "aureum_farm.detect_need_client", "Attach AureumFarm to a Ragnarok game window before running the memory detector." },
            { "aureum_farm.detect_title", "Zeny Memory Auto-Detector" },
            { "aureum_farm.detect_step1", "1. Enter your EXACT current in-game Zeny and click Scan:" },
            { "aureum_farm.detect_btn_scan", "1. Scan" },
            { "aureum_farm.detect_step2", "2. Spend or earn 1z+ in-game (buy/sell an item) and click Filter:" },
            { "aureum_farm.detect_btn_refine", "2. Filter" },
            { "aureum_farm.detect_hint_initial", "Attach to client, type the exact Zeny shown in Alt+V, and click '1. Scan'." },
            { "aureum_farm.detect_refresh", "Refresh Values" },
            { "aureum_farm.detect_use", "Use Selected" },
            { "aureum_farm.detect_found_count", "Found {0} candidate addresses. Change your Zeny in-game and run step 2 to narrow down." },
            { "aureum_farm.detect_found_exact", "1 exact address found! Select it and click 'Use Selected'." },
            { "aureum_farm.mem_no_addr_short", "No address" },
            { "aureum_farm.mem_need_detect", "Enter a hex address or click 'Detect Zeny'." },
            { "aureum_farm.mem_read_fail", "Failed reading address {0}. If the client restarted, detect the address again." },
            { "tooltip.aureum_farm_start", "Starts or stops the farm timer and automatic Zeny tracking." },
            { "tooltip.aureum_farm_reset", "Resets session gains and timer while keeping current Zeny as the baseline." },
            { "tooltip.aureum_farm_settings", "Opens advanced settings (Hex Address, 2-step Auto-Detector, and optional Screen OCR)." },
            { "tooltip.aureum_farm_refresh", "Refreshes current Zeny balance and character info now." },
            { "tooltip.aureum_farm_loot", "Adds estimated value of drops, cards, or items sold to your session profit (supports 500k, 2.5m)." },
            { "tooltip.aureum_farm_manual", "Manually update your current Zeny without needing screen capture." },
            { "tooltip.aureum_farm_hud", "Opens a compact TopMost floating Mini-HUD over the game showing Zeny/h and time." },
            { "tooltip.aureum_farm_town", "Automatically pauses the farm timer while your character is inside a town." }
        };
    }
}
