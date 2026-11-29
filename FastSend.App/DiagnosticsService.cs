using System.Text;

namespace FastSend.App;

internal static class DiagnosticsService
{
    /// <summary>
    /// Relatório para copiar ao usuário. Não inclui códigos, tokens, segredos,
    /// nomes de arquivos nem endereços completos de contatos.
    /// </summary>
    public static string Build(ProfileStore store, FriendService friends, LocalSettings settings, string? lastTransport = null, double? lastRttMs = null)
    {
        var net = RemoteAccess.Inspect();
        var sb = new StringBuilder();
        sb.AppendLine("FastSend — diagnóstico");
        sb.AppendLine($"versão: v{UpdateService.CurrentVersion}");
        sb.AppendLine($"sistema: {Environment.OSVersion} / exe: {(Environment.ProcessPath is null ? "?" : "ok")}");
        sb.AppendLine($"portas: transferência 7777 · controle {CtrlProto.ControlPort}");
        sb.AppendLine($"serviço de amizade: {(friends.Listening ? "ativo" : "indisponível")}");
        sb.AppendLine($"tailscale: {(net.TailscaleDetected ? "sim" : "não")} ({net.TailscaleIp})");
        sb.AppendLine($"ip privado: {(net.HasPrivate ? "sim" : "não")} · ip público: {(net.HasPublic ? "sim" : "não")}");
        sb.AppendLine($"endpoint público/ddns configurado: {(string.IsNullOrWhiteSpace(settings.PublicHost) ? "não" : "sim")}");
        sb.AppendLine($"quic: {(NetHelpers.IsQuicSupported ? "suportado" : "não suportado")} · tcp: disponível");
        sb.AppendLine($"nat: não disponível · perda de pacotes: não disponível · upload/download: não disponível");
        var relay = settings.RelayEnabled
            ? (string.IsNullOrWhiteSpace(settings.RelayUrl) ? "ativado sem URL" : "configurado")
            : "desativado";
        sb.AppendLine($"relay: {relay} · stun: {(string.IsNullOrWhiteSpace(settings.StunServer) ? "não configurado" : settings.StunServer.Trim())} · workers ativos: não disponível");
        sb.AppendLine($"contatos: {store.Contacts.Count} · convites ativos: {store.InviteTokens.Count}");
        sb.AppendLine($"pedidos pendentes: {settings.PendingRequests.Count} · histórico: {settings.History.Count}");
        sb.AppendLine($"rede: {net.Summary}");
        var latencyText = lastRttMs.HasValue && lastRttMs.Value >= 0 ? $" · latência {lastRttMs.Value:0.#}ms" : "";
        sb.AppendLine($"última transferência: transport {(string.IsNullOrWhiteSpace(lastTransport) ? "—" : lastTransport)}{latencyText}");
        sb.AppendLine();
        sb.AppendLine("últimos erros:");
        sb.AppendLine(AppLog.Tail());
        return sb.ToString();
    }
}
