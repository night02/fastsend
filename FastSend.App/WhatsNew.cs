namespace FastSend.App;

/// <summary>
/// Texto curto das novidades exibido na primeira execução após uma atualização.
/// É local, não depende da rede e complementa as notas baixadas da release.
/// </summary>
internal static class WhatsNew
{
    public static string Text(string version) =>
        $"NOVIDADES NA v{version}\n\n" +
        "• Interface remodelada (v0.5): navegação, cards, feedback visual e empty states mais claros.\n" +
        "• Configurações organizadas: avançado e diagnóstico agora ficam em painel expansível.\n" +
        "• Métricas honestas: transporte/RTT reais; itens não medidos mostram Não disponível.\n" +
        "• Sala com validade de 30 minutos, contagem regressiva e botão Revogar.\n" +
        "• Cancelar envio ou download com opção de apagar o parcial.\n" +
        "• Vários arquivos/pastas soltos de uma vez por arraste.\n" +
        "• Histórico completo com busca, limpeza e Abrir pasta.\n" +
        "• Amigos com presença automática, apelido local e bloqueio.\n" +
        "• Motor P2P v0.4: pipeline de chunks, tamanho adaptativo e workers dinâmicos.\n" +
        "• Hash em segundo plano e manifesto v2 com verificação SHA-256.\n" +
        "• QUIC quando disponível, com fallback TCP automático; STUN opcional e relay configurável.\n" +
        "• Retomada reforçada: flush por chunk e estado salvo a cada 2 chunks.\n" +
        "• Velocidade suavizada, ETA e status com transporte, latência e diagnóstico copiável.\n" +
        "• Selftests corrigidos: STUN sintético e exit code que falha de verdade quando há erro.";
}
