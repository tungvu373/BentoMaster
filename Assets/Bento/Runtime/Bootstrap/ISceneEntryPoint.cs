namespace Bento.Runtime.Bootstrap
{
    public interface ISceneEntryPoint
    {
        void InitializeScene(AppServices services, string payloadLevelId = null);
    }
}
