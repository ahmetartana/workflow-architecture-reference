import React, { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import './style.css';

const states = { pending: 'Pending', approved: 'Approved', rejected: 'Rejected' };

async function readApprovals() {
  const response = await fetch('/api/approvals');
  if (!response.ok) throw new Error('Could not load approval requests.');
  return response.json();
}

function App() {
  const [requests, setRequests] = useState([]);
  const [loading, setLoading] = useState(true);
  const [loadError, setLoadError] = useState(null);
  const [command, setCommand] = useState(null);
  const [sending, setSending] = useState(false);
  const [message, setMessage] = useState('');
  const [uncertain, setUncertain] = useState(false);

  async function refresh() {
    setLoading(true);
    setLoadError(null);
    try {
      setRequests(await readApprovals());
    } catch {
      setLoadError('Could not load approval requests. Check that the API is running.');
    } finally {
      setLoading(false);
    }
  }
  useEffect(() => { void refresh(); }, []);

  async function send(attempt) {
    setCommand(attempt);
    setSending(true);
    setMessage('');
    try {
      const response = await fetch(`/api/approvals/${encodeURIComponent(attempt.id)}/decision`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'Idempotency-Key': attempt.key },
        body: JSON.stringify({ decision: attempt.decision })
      });
      if (response.status >= 500) throw Error('Server result is uncertain');
      const result = await response.json();
      if (response.ok) {
        setRequests(old => old.map(row => row.id === result.request.id ? result.request : row));
        setMessage(result.replay ? 'The saved decision was returned.' : 'Decision recorded.');
      } else {
        setMessage(result.error ?? 'Decision could not be recorded.');
        await refresh();
      }
      setCommand(null);
      setUncertain(false);
    } catch {
      setUncertain(true);
      setMessage('The outcome is unknown. Retry sends the same decision and key.');
    } finally {
      setSending(false);
    }
  }

  return (
    <main>
      <header>
        <p className="eyebrow">Architecture reference</p>
        <h1>Approval requests</h1>
        <p>Two sample requests, one final decision each.</p>
      </header>
      <p role="status" className="feedback">{loading ? 'Loading…' : message}</p>
      {loadError && <p role="alert">{loadError} <button onClick={refresh}>Reload</button></p>}
      {uncertain && command && <button disabled={sending} onClick={() => send(command)}>Retry same decision</button>}
      <ul className="requests">
        {requests.map(item => (
          <li key={item.id}>
            <div><span className="eyebrow">{item.id}</span><h2>{item.title}</h2></div>
            <div className="decision">
              <span className="status">{states[item.state]}</span>
              {item.state === 'pending' && (
                <>
                  <button disabled={sending || uncertain} onClick={() => send({ id: item.id, decision: 'approve', key: crypto.randomUUID() })}>Approve</button>
                  <button disabled={sending || uncertain} onClick={() => send({ id: item.id, decision: 'reject', key: crypto.randomUUID() })}>Reject</button>
                </>
              )}
            </div>
          </li>
        ))}
      </ul>
    </main>
  );
}

createRoot(document.getElementById('root')).render(<App />);
