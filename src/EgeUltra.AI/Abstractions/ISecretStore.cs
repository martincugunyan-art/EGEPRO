namespace EgeUltra.AI.Abstractions;

public interface ISecretStore
{
    bool IsAvailable { get; }
    string? LastError { get; }
    void Save(string keyName, string secret);
    bool TryRead(string keyName, out string secret);
    void Delete(string keyName);
}
