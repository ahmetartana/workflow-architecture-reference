using Workflow.Core;

static ApprovalWorkflow NewWorkflow() => new([
    new("A", "Mock request", ApprovalState.Pending, 0),
    new("B", "Another mock request", ApprovalState.Pending, 0)
]);

static void Expect(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

var replayWorkflow = NewWorkflow();
var first = replayWorkflow.Decide("A", Decision.Approve, "one");
var repeat = replayWorkflow.Decide("A", Decision.Approve, "one");
Expect(first is { Failure: Failure.None, Replay: false, Request.State: ApprovalState.Approved, Request.Version: 1 }, "First command should approve once.");
Expect(repeat is { Failure: Failure.None, Replay: true } && repeat.Request == first.Request, "Retry should replay the committed snapshot.");
Expect(replayWorkflow.Decide("A", Decision.Reject, "one").Failure == Failure.KeyConflict, "Key cannot be reused with a different payload.");
Expect(replayWorkflow.Decide("B", Decision.Approve, "one").Failure == Failure.KeyConflict, "Key cannot be reused for a different request.");
Expect(replayWorkflow.Decide("missing", Decision.Approve, "two").Failure == Failure.RequestNotFound, "Unknown request should be reported.");
Console.WriteLine("PASS replay, key misuse, and missing request");

var concurrentWorkflow = NewWorkflow();
var sameKey = new DecisionResult[64];
Parallel.For(0, sameKey.Length, index => sameKey[index] = concurrentWorkflow.Decide("A", Decision.Approve, "same"));
Expect(sameKey.Count(x => !x.Replay) == 1 && sameKey.All(x => x.Failure == Failure.None && x.Request?.Version == 1), "Concurrent retries should apply exactly one transition.");
Console.WriteLine("PASS concurrent retries with one key");

var racingWorkflow = NewWorkflow();
var differentKeys = new DecisionResult[64];
Parallel.For(0, differentKeys.Length, index =>
    differentKeys[index] = racingWorkflow.Decide("A", index % 2 == 0 ? Decision.Approve : Decision.Reject, $"unique-{index}"));
Expect(differentKeys.Count(x => x.Failure == Failure.None) == 1, "Only one competing decision may succeed.");
Expect(differentKeys.Count(x => x.Failure == Failure.AlreadyDecided) == 63, "The other decisions must conflict.");
Expect(racingWorkflow.List().Single(x => x.Id == "A").Version == 1, "The stored request must retain version 1.");
Console.WriteLine("PASS racing decisions with distinct keys");
