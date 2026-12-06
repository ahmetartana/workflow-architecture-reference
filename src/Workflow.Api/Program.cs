using System.Text.Json;
using System.Text.Json.Serialization;
using Workflow.Core;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));
builder.Services.AddSingleton(new ApprovalWorkflow([
    new("AR-101", "Renew team design tools", ApprovalState.Pending, 0),
    new("AR-102", "Approve accessibility review", ApprovalState.Pending, 0)
]));
var app = builder.Build();

app.MapGet("/api/approvals", (ApprovalWorkflow workflow) => workflow.List());
app.MapPost("/api/approvals/{id}/decision", IResult (
    string id, DecisionCommand command, HttpRequest request, ApprovalWorkflow workflow) =>
{
    var values = request.Headers["Idempotency-Key"];
    var key = values.Count == 1 ? values[0] : null;
    if (key is null || !Guid.TryParseExact(key, "D", out var normalized))
        return Results.BadRequest(new { error = "Supply one UUID Idempotency-Key header." });

    Decision? decision = command.Decision switch { "approve" => Decision.Approve, "reject" => Decision.Reject, _ => null };
    if (decision is null) return Results.BadRequest(new { error = "Use approve or reject for decision." });

    var result = workflow.Decide(id, decision.Value, normalized.ToString("D"));
    return result.Failure switch
    {
        Failure.None => Results.Ok(new { request = result.Request, replay = result.Replay }),
        Failure.RequestNotFound => Results.NotFound(new { error = "Approval request not found." }),
        Failure.KeyConflict => Results.Conflict(new { error = "This key was already used for another decision." }),
        _ => Results.Conflict(new { error = "This request already has a final decision." })
    };
});

app.Run();

public sealed record DecisionCommand(string? Decision);
