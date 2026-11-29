namespace FastSend.App;

/// <summary>
/// Texto curto das novidades exibido na primeira execução após uma atualização.
/// É local, não depende da rede e complementa as notas baixadas da release.
/// </summary>
internal static class WhatsNew
{
    public static string Text(string version) =>
        $"NOVIDADES NA v{version}\n\n" +
        "• Sala com validade de 30 minutos, contagem regressiva e botão Revogar.\n" +
        "• Cancelar envio ou download com opção de apagar o parcial.\n" +
        "• Vários arquivos/pastas soltos de uma vez por arraste.\n" +
        "• Histórico completo com busca, limpeza e Abrir pasta.\n" +
        "• Amigos com presença automática, apelido local e bloqueio.\n" +
        "• Testes de interface incluídos no repositório.";
}
