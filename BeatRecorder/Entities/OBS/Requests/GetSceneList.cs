namespace BeatRecorder.Entities.OBS;

internal class GetSceneList : BaseRequest
{
    internal GetSceneList()
    {
        this.op = 6;
        this.d = new JObject
        {
            ["requestType"] = "GetSceneList",
            ["requestId"] = Guid.NewGuid().ToString(),
        };
    }
}
