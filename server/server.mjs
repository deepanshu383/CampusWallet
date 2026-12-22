import { MongoClient } from 'mongodb';
import { makeServer } from './api.mjs';

const uri = process.env.MONGODB_URI ?? '';
const port = Number(process.env.PORT || '5088');
const host = process.env.HOST || '127.0.0.1';
const database = process.env.MONGODB_DB || 'campuswallet';
const local = /^mongodb:\/\/(127\.0\.0\.1|localhost)(:\d+)?(\/[^?]*)?$/.test(uri);
if ((!local && (!uri.startsWith('mongodb+srv://') || /[?&](?:tls|ssl|tlsInsecure|tlsAllowInvalidCertificates|tlsAllowInvalidHostnames)=/i.test(uri))) ||
    !/^[a-zA-Z0-9_-]{1,48}$/.test(database)) {
  console.error('Set MONGODB_URI to an Atlas SRV URI or a loopback development database. See CLOUD_SETUP.md.');
  process.exit(1);
}

let client;
try {
  client = new MongoClient(uri, {
    appName: 'CampusWallet',
    // One shared client for a small student app on a free cluster. Leave room for other connections.
    maxPoolSize: 12,
    // Fail a missing primary before the 25-second desktop request timeout.
    serverSelectionTimeoutMS: 8000,
    // Wait for a majority acknowledgement. Atlas requires TLS, local tests use loopback.
    retryWrites: true, writeConcern: { w: 'majority' }, tls: !local
  });
  await client.connect();
  const server = await makeServer(client.db(database), { registration: process.env.ALLOW_SIGNUP !== 'false' });
  server.on('error', async () => {
    console.error('Could not listen on the configured port. Check HOST and PORT.');
    await client.close();
    process.exitCode = 1;
  });
  server.listen(port, host, () => console.log('Campus Wallet is connected to MongoDB. Listening on ' + host + ':' + port));
  const stop = () => server.close(() => client.close());
  process.once('SIGINT', stop);
  process.once('SIGTERM', stop);
} catch {
  console.error('Startup failed. Check your MongoDB URI, database permissions and Atlas IP access list.');
  await client?.close();
  process.exitCode = 1;
}
