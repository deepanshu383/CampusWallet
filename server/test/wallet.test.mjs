import test from 'node:test';
import assert from 'node:assert/strict';
import { randomUUID } from 'node:crypto';
import { once } from 'node:events';
import { MongoClient } from 'mongodb';
import { makeServer } from '../api.mjs';
import { emptyWallet } from '../wallet.mjs';

test('Campus Wallet API on an isolated local MongoDB', async t => {
  const uri = process.env.TEST_MONGODB_URI || 'mongodb://127.0.0.1:27017';
  assert.match(uri, /^mongodb:\/\/127\.0\.0\.1(:\d+)?\/?$/, 'Tests require a disposable loopback MongoDB');
  const client = new MongoClient(uri, { serverSelectionTimeoutMS: 4000 });
  const db = client.db('cw_test_' + randomUUID().replaceAll('-', ''));
  await client.connect();
  const server = await makeServer(db);
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  t.after(async () => {
    server.close();
    try { await db.dropDatabase(); } finally { await client.close(); }
  });
  const base = 'http://127.0.0.1:' + server.address().port + '/v1/';
  async function request(path, token, body, expected = 200) {
    const result = await fetch(base + path, {
      method: body ? 'POST' : 'GET',
      headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: 'Bearer ' + token } : {}) },
      body: body && JSON.stringify(body)
    });
    const data = await result.json();
    assert.equal(result.status, expected, path + ' ' + (data.error || ''));
    return data;
  }
  const password = randomUUID();
  const alice = { username: 'Alice', password };
  const a = (await request('register', null, alice)).token;
  const b = (await request('register', null, { username: 'bob', password })).token;
  const row = { id: 2, name: 'Aman' };
  const add = { type: 'addPerson', version: 0, person: row };

  await t.test('auth requires the right password and unique name, with no raw tokens or passwords stored', async () => {
    await request('wallet', null, null, 401);
    await request('login', null, { ...alice, password: randomUUID() }, 401);
    await request('register', null, { ...alice, username: 'alice' }, 409);
    const acct = await db.collection('accounts').findOne({ _id: 'alice' });
    assert.ok(!JSON.stringify(acct).includes(password));
    assert.equal(await db.collection('sessions').countDocuments({ _id: a }), 0);
    assert.deepEqual(Object.keys(await request('wallet', a)).sort(), ['version','wallet']);
  });
  await t.test('concurrent writes have exactly one winner', async () => {
    const results = await Promise.all([add, add].map(async data => (await fetch(base + 'change', {
      method: 'POST', headers: { Authorization: 'Bearer ' + a, 'Content-Type': 'application/json' },
      body: JSON.stringify(data)
    })).status));
    assert.deepEqual(results.sort(), [200,409]);
  });
  await t.test('a user cannot direct a write to another account', async () => {
    await request('change', b, { ...add, person: { id: 2, name: 'Riya' }, owner: 'alice', _id: 'alice' });
    assert.equal((await request('wallet', a)).wallet.people[1].name, 'Aman');
    assert.equal((await request('wallet', b)).wallet.people[1].name, 'Riya');
    await request('change', a, { type: 'import', version: 1, wallet: emptyWallet() }, 409);
  });
  await t.test('invalid shares, duplicate people and bad references leave version unchanged', async () => {
    const expense = { id: 1, paidBy: 1, total: 100, day: '2025-01-04', mode: '', category: 'Rent',
      title: 'Rent', shares: [{ personId: 2, amount: 99 }] };
    await request('change', a, { type: 'addExpense', version: 1, expense }, 400);
    await request('change', a, { ...add, version: 1, person: { id: 3, name: 'aman' } }, 400);
    await request('change', a, { type: 'addPayment', version: 1,
      payment: { id: 1, day: '2025-01-04', from: 1, to: 7, amount: 800 } }, 400);
    assert.equal((await request('wallet', a)).version, 1);
  });
  await t.test('logout invalidates one session and expired sessions are refused even before TTL cleanup', async () => {
    const second = (await request('login', null, alice)).token;
    await request('logout', a, {});
    await request('wallet', a, null, 401);
    assert.equal((await request('wallet', second)).wallet.people.length, 2);
    await db.collection('sessions').updateMany({ owner: 'alice' }, { $set: { expiresAt: new Date(0) } });
    await request('wallet', second, null, 401);
    await request('wallet', b);
  });
});
