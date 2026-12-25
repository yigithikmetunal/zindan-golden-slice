using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Zindan.Core
{
    [Serializable]
    public sealed class CharacterDraft
    {
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("classType")] public CharacterClassType ClassType { get; set; } = CharacterClassType.Warrior;
        [JsonProperty("portraitId")] public string PortraitId { get; set; } = string.Empty;
        [JsonProperty("playerLabel")] public string PlayerLabel { get; set; } = string.Empty;
    }

    /// <summary>
    /// JSON-serializable command creating a custom 1-5 hero party from PartySetup drafts.
    /// </summary>
    [Serializable]
    public sealed class CreateCustomPartyCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(CreateCustomPartyCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = "party";
        [JsonProperty("playMode")] public GamePlayMode PlayMode { get; set; } = GamePlayMode.Solo;
        [JsonProperty("campaignMode")] public bool CampaignMode { get; set; } = true;
        [JsonProperty("drafts")] public List<CharacterDraft> Drafts { get; set; } = new List<CharacterDraft>();
    }

    [Serializable]
    public sealed class BardSootheClockCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(BardSootheClockCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class RogueFlipDieCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(RogueFlipDieCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
    }

    [Serializable]
    public sealed class RogueSplitDieCommand : IGameCommand
    {
        [JsonProperty("commandType")] public string CommandType => nameof(RogueSplitDieCommand);
        [JsonProperty("actorId")] public string ActorId { get; set; } = string.Empty;
        [JsonProperty("dieId")] public string DieId { get; set; } = string.Empty;
    }
}
