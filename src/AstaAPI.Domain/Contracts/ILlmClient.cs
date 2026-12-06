namespace AstaAPI.Domain.Contracts
{
    /// <summary>
    /// Cliente de LLM. Outras LLMs entram como novas implementações desta interface.
    /// </summary>
    public interface ILlmClient
    {
        Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default
        );
    }
}
