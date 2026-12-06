namespace Workflow.Core;

public enum ApprovalState { Pending, Approved, Rejected }
public enum Decision { Approve, Reject }
public enum Failure { None, RequestNotFound, KeyConflict, AlreadyDecided }

public sealed record ApprovalRequest(string Id, string Title, ApprovalState State, int Version);
public sealed record DecisionResult(ApprovalRequest? Request, Failure Failure = Failure.None, bool Replay = false);

public sealed class ApprovalWorkflow(IEnumerable<ApprovalRequest> seed)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, ApprovalRequest> _requests = seed.ToDictionary(item => item.Id);
    private readonly Dictionary<string, AppliedDecision> _receipts = new(StringComparer.Ordinal);

    public IReadOnlyList<ApprovalRequest> List()
    {
        lock (_gate) return _requests.Values.OrderBy(x => x.Id).ToArray();
    }

    public DecisionResult Decide(string requestId, Decision decision, string key)
    {
        if (!Enum.IsDefined(decision)) throw new ArgumentOutOfRangeException(nameof(decision));
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        lock (_gate)
        {
            if (_receipts.TryGetValue(key, out var previous))
                return previous.RequestId == requestId && previous.Decision == decision
                    ? new(previous.Snapshot, Replay: true)
                    : new(null, Failure.KeyConflict);

            if (!_requests.TryGetValue(requestId, out var request))
                return new(null, Failure.RequestNotFound);
            if (request.State != ApprovalState.Pending)
                return new(request, Failure.AlreadyDecided);

            // Store the transition and its receipt atomically in this process.
            var state = decision == Decision.Approve ? ApprovalState.Approved : ApprovalState.Rejected;
            var snapshot = request with { State = state, Version = request.Version + 1 };
            _requests[requestId] = snapshot;
            _receipts.Add(key, new(requestId, decision, snapshot));
            return new(snapshot);
        }
    }

    private sealed record AppliedDecision(string RequestId, Decision Decision, ApprovalRequest Snapshot);
}
