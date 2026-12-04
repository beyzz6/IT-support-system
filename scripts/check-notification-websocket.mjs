const { SMOKE_URL, SMOKE_ADMIN, SMOKE_RECIPIENT, SMOKE_TICKET, SMOKE_TECHNICIAN } = process.env;
const hub = new URL('/hubs/notifications', SMOKE_URL);
const negotiate = new URL(`${hub.pathname}/negotiate?negotiateVersion=1`, hub);
const response = await fetch(negotiate, {
  method: 'POST', headers: { Authorization: `Bearer ${SMOKE_RECIPIENT}` }, signal: AbortSignal.timeout(10000),
});
if (!response.ok) throw new Error(`SignalR negotiation returned ${response.status}`);
const { connectionToken } = await response.json();
hub.protocol = 'ws:';
hub.searchParams.set('id', connectionToken);
hub.searchParams.set('access_token', SMOKE_RECIPIENT);

const socket = new WebSocket(hub);
try {
  await new Promise((resolve, reject) => {
    const deadline = setTimeout(() => reject(new Error('SignalR notification timed out')), 20000);
    const finish = (error) => {
      clearTimeout(deadline);
      if (error) reject(error);
      else resolve();
    };
    let handshaken = false;
    let assigned = false;
    let notified = false;
    socket.addEventListener('open', () => socket.send('{"protocol":"json","version":1}\u001e'));
    socket.addEventListener('error', () => finish(new Error('SignalR WebSocket failed')));
    socket.addEventListener('close', () => finish(new Error('SignalR WebSocket closed')));
    socket.addEventListener('message', async ({ data }) => {
      try {
        for (const record of data.split('\u001e').filter(Boolean)) {
          const message = JSON.parse(record);
          if (!handshaken) {
            if (message.error) throw new Error('SignalR rejected the JSON handshake');
            handshaken = true;
            const assignment = await fetch(`${SMOKE_URL}/api/Incident/${SMOKE_TICKET}/assign`, {
              method: 'PUT', signal: AbortSignal.timeout(10000),
              headers: { Authorization: `Bearer ${SMOKE_ADMIN}`, 'Content-Type': 'application/json' },
              body: JSON.stringify({ technicianId: Number(SMOKE_TECHNICIAN) }),
            });
            if (!assignment.ok) throw new Error(`Assignment returned ${assignment.status}`);
            assigned = true;
          } else if (message.type === 1 && message.target === 'NotificationsChanged') {
            notified = true;
          }
          if (assigned && notified) finish();
        }
      } catch (error) {
        finish(error);
      }
    });
  });
} finally {
  socket.close();
}
