namespace BeatRecorder.Entities.OBS.Legacy;

internal class GetSceneListRequest : BaseRequest
{
    internal const string Id = "beatrecorder-scene-list";

    internal GetSceneListRequest()
    {
        this.RequestType = "GetSceneList";
        this.MessageId = Id;
    }
}
