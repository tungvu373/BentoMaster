namespace Bento.Persistence
{
    public interface ISaveRepository
    {
        SaveLoadResult Load();
        bool Save(PlayerSaveData data);
        void DeleteAll();
    }
}
