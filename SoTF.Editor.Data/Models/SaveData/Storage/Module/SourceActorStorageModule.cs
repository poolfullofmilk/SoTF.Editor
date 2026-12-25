using Newtonsoft.Json;

namespace SoTF.Editor.Data.Models.SaveData.Storage.Module;

public sealed record SourceActorStorageModule(
    [property: JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        int SourceActorType,
    [property: JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] int ActorSeed = 0
) : BaseStorageModule(1);
