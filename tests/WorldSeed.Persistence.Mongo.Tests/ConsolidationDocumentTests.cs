using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using WorldSeed.GameData;
using WorldSeed.SchemaTranslation;

namespace WorldSeed.Persistence.Mongo.Tests;

public class ConsolidationDocumentTests
{
    [Fact]
    public void Transition_audit_round_trips_and_older_records_without_it_remain_readable()
    {
        var record = new SchemaTransitionRecord("transition", "project", "0.1", "proposal", 1, 2,
            SchemaTransitionKind.ContentTypeConsolidation, "old-schema", "old-data", "new-schema", "new-data", DateTimeOffset.UtcNow,
            new ContentTypeConsolidationAudit([new("scene", ["scenePrompt"])], "fingerprint", ["Preserve Fields."],
                [new DefinitionSource("scenePrompt", ["rule-1"])], [new ContentTypeFieldMapping("scenePrompt", "text", "scene", "text")]));
        var restored = BsonSerializer.Deserialize<SchemaTransitionRecord>(record.ToBson());
        Assert.Equal("scenePrompt", restored.Consolidation!.Groups[0].SourceTypeIds[0]);
        Assert.Equal("fingerprint", restored.Consolidation.PreviewFingerprint);
        Assert.Equal("rule-1", restored.Consolidation.PreviousDefinitionSources![0].WorkingRuleIds[0]);
        Assert.Equal("scene", restored.Consolidation.FieldMappings![0].TargetTypeId);
        var legacy = record.ToBsonDocument();
        legacy.Remove(nameof(SchemaTransitionRecord.Consolidation));
        Assert.Null(BsonSerializer.Deserialize<SchemaTransitionRecord>(legacy).Consolidation);
    }
}
