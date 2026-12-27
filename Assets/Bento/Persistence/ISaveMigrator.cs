namespace Bento.Persistence
{
    public interface ISaveMigrator
    {
        int FromVersion { get; }
        int ToVersion { get; }
        string MigratePayload(string payloadJson);
    }
}
