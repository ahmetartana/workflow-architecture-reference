import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';

const base = process.env.WORKFLOW_API_URL ?? 'http://127.0.0.1:5080';
const key = randomUUID();
const list = () => fetch(new URL('/api/approvals', base));
let initial;
for (let attempt = 0; attempt < 40; attempt++) {
  try {
    const response = await list();
    if (response.ok) {
      initial = await response.json();
      break;
    }
  } catch {
    // Allow time for the API to start in CI.
  }
  await new Promise(resolve => setTimeout(resolve, 250));
}
assert.ok(initial, 'Could not reach the approval API. Start it first.');
const id = 'AR-101';
assert.equal(initial.find(row => row.id === id)?.state, 'pending',
  'The demo needs a fresh API session. Restart the API and run it again.');

async function decide(decision, commandKey) {
  const response = await fetch(new URL(`/api/approvals/${id}/decision`, base), {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'Idempotency-Key': commandKey },
    body: JSON.stringify({ decision })
  });
  return { status: response.status, body: await response.json() };
}

console.log('Approval AR-101 starts as pending (version 0).');
const approved = await decide('approve', key);
assert.equal(approved.status, 200);
assert.equal(approved.body.request.state, 'approved');
assert.equal(approved.body.request.version, 1);
assert.equal(approved.body.replay, false);
console.log('1. Approve              200  approved, version 1');

const retried = await decide('approve', key);
assert.equal(retried.status, 200);
assert.equal(retried.body.replay, true);
assert.deepEqual(retried.body.request, approved.body.request);
console.log('2. Retry with same key  200  replay, still version 1');

const conflict = await decide('reject', key);
assert.equal(conflict.status, 409);
console.log('3. Change the decision  409  key already used');

const final = await decide('reject', randomUUID());
assert.equal(final.status, 409);
const after = await list();
assert.equal(after.status, 200);
assert.deepEqual((await after.json()).find(row => row.id === id), approved.body.request);
console.log('4. Try a new key        409  decision is already final');
