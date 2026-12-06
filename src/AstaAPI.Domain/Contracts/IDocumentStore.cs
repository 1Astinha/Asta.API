namespace AstaAPI.Domain.Contracts
{
    /// <summary>
    /// Armazena documentos serializados por chave, com TTL opcional.
    /// </summary>
    public interface IDocumentStore
    {
        Task SaveAsync<T>(string key, T document, TimeSpan? ttl = null);
        Task<T?> GetAsync<T>(string key);
    }
}
