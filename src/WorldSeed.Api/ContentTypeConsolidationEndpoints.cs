using WorldSeed.GameData;
using WorldSeed.SchemaTranslation;
using WorldSeed.WorkingRules;

namespace WorldSeed.Api;

internal static class ContentTypeConsolidationEndpoints
{
    internal static void MapContentTypeConsolidation(this RouteGroupBuilder projects)
    {
        projects.MapPost("/{projectId}/content-type-consolidation/{operation}", async (
            string projectId, string operation, ContentTypeConsolidationRequest request,
            IProjectSchemaProposalStore proposals, IActiveGameSchemaStore schemas, IProjectGameDataStore data,
            IWorkingRuleSetStore rules, ISchemaTransitionStore transitions, CancellationToken token) =>
        {
            if (operation is not ("preview" or "apply")) return Results.NotFound();
            var proposal = await proposals.LoadAsync(projectId, token);
            var active = await schemas.LoadAsync(projectId, token);
            var gameData = await data.LoadAsync(projectId, token);
            var ruleSet = await rules.LoadAsync(projectId, token);
            if (proposal is null || active is null || gameData is null || ruleSet is null)
                return Results.Conflict("Load A Project With Current Rules, An Active Schema And Game Data Before Consolidating.");
            try
            {
                if (operation == "preview") return Results.Ok(ContentTypeConsolidationService.Prepare(proposal, active, gameData, ruleSet, request.Groups, DateTimeOffset.UtcNow).Preview);
                var result = await ContentTypeConsolidationService.ApplyAsync(proposal, active, gameData, ruleSet, request,
                    proposals, schemas, data, transitions, DateTimeOffset.UtcNow, token);
                return Results.Ok(result.Preview);
            }
            catch (GameDataFormatException ex) { return Results.Conflict(ex.Message); }
        });
    }
}
