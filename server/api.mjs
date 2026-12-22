import { createServer } from 'node:http';
import { randomBytes, createHash, scrypt, timingSafeEqual } from 'node:crypto';
import { promisify } from 'node:util';
import { changeWallet, check, emptyWallet, RequestError } from './wallet.mjs';

const derive = promisify(scrypt);
const hash = s => createHash('sha256').update(s).digest('hex');
const token = () => randomBytes(32).toString('hex');
const keyOptions = { N: 32768, r: 8, p: 3, maxmem: 64 * 1024 * 1024 };
const oneHour = 3600000;
const blankSalt = token();

async function readJson(req, maxBytes) {
  check(/^application\/json(?:;|$)/i.test(req.headers['content-type'] || ''), 415, 'json_only');
  check(!req.headers['content-encoding'], 415, 'plain_only');
  check(Number(req.headers['content-length'] || 0) <= maxBytes, 413, 'too_large');
  const parts = [];
  let length = 0;
  for await (const part of req) {
    length += part.length;
    check(length <= maxBytes, 413, 'too_large');
    parts.push(part);
  }
  let body;
  try { body = JSON.parse(Buffer.concat(parts).toString('utf8')); }
  catch { throw new RequestError(400, 'invalid_json'); }
  check(body && typeof body === 'object' && !Array.isArray(body));
  return body;
}

export async function makeServer(db, { registration = true } = {}) {
  const accounts = db.collection('accounts');
  const sessions = db.collection('sessions');
  const limits = db.collection('auth_limits');
  await Promise.all([sessions, limits].map(c => c.createIndex({ expiresAt: 1 }, { expireAfterSeconds: 0 })));
  let active = 0;

  async function throttle(key, max) {
    const now = Date.now();
    const span = 10 * 60 * 1000;
    const count = await limits.findOneAndUpdate(
      { _id: hash(key) + ':' + Math.floor(now / span) },
      { $inc: { tries: 1 }, $setOnInsert: { expiresAt: new Date(now + 2 * span) } },
      { upsert: true, returnDocument: 'after', includeResultMetadata: false }
    );
    check(count.tries <= max, 429, 'try_later');
  }

  async function authenticate(req, register) {
    check(!register || registration, 403, 'registration_closed');
    const { username, password } = await readJson(req, 2048);
    check(typeof username === 'string' && /^[a-zA-Z0-9_]{3,32}$/.test(username));
    check(typeof password === 'string' && password.length >= 12 && password.length <= 128 &&
          password.isWellFormed() && password.trim().length > 0);
    const owner = username.toLowerCase();
    await throttle('peer:' + req.socket.remoteAddress, 150);
    await throttle('account:' + owner, 12);
    check(active < 4, 429, 'try_later');
    active++;
    try {
      const record = register ? null : await accounts.findOne({ _id: owner }, {
        projection: { passwordHash: 1, salt: 1 }
      });
      const salt = register ? token() : record?.salt ?? blankSalt;
      const key = await derive(password, salt, 64, keyOptions);
      if (register) {
        try {
          await accounts.insertOne({ _id: owner, salt, passwordHash: key.toString('hex'),
            wallet: emptyWallet(), version: 0, createdAt: new Date() });
        } catch (e) {
          if (e.code === 11000) throw new RequestError(409, 'name_taken');
          throw e;
        }
      } else {
        check(record && timingSafeEqual(key, Buffer.from(record.passwordHash, 'hex')), 401, 'bad_login');
      }
      const bearer = token();
      await sessions.insertOne({ _id: hash(bearer), owner, expiresAt: new Date(Date.now() + 12 * oneHour) });
      return { token: bearer };
    } finally { active--; }
  }

  async function route(req) {
    const path = req.method + ' ' + req.url;
    if (path === 'GET /health') {
      await db.command({ ping: 1 });
      return { ok: true };
    }
    if (path === 'POST /v1/register' || path === 'POST /v1/login') {
      return authenticate(req, path === 'POST /v1/register');
    }
    const bearer = /^Bearer ([a-f0-9]{64})$/.exec(req.headers.authorization || '');
    check(bearer, 401, 'sign_in');
    const key = hash(bearer[1]);
    const session = await sessions.findOne({ _id: key, expiresAt: { $gt: new Date() } });
    check(session, 401, 'sign_in');
    if (path === 'POST /v1/logout') {
      await sessions.deleteOne({ _id: key });
      return { ok: true };
    }
    if (path === 'GET /v1/wallet') {
      const data = await accounts.findOne({ _id: session.owner }, { projection: { _id: 0, version: 1, wallet: 1 } });
      check(data, 401, 'sign_in');
      return data;
    }
    if (path === 'POST /v1/change') {
      const data = await readJson(req, 8 * 1024 * 1024);
      return changeWallet(accounts, session.owner, data);
    }
    throw new RequestError(404, 'not_found');
  }

  return createServer({ requestTimeout: 30000, headersTimeout: 10000 }, async (req, res) => {
    res.setHeader('Cache-Control', 'no-store');
    res.setHeader('Content-Type', 'application/json; charset=utf-8');
    res.setHeader('X-Content-Type-Options', 'nosniff');
    try {
      res.end(JSON.stringify(await route(req)));
    } catch (e) {
      const expected = e instanceof RequestError;
      const size = [10334, 17419].includes(e.code) || e.name === 'MongoInvalidArgumentError';
      res.statusCode = expected ? e.status : size ? 413 : 503;
      res.end(JSON.stringify({ error: expected ? e.message : size ? 'too_large' : 'unavailable' }));
    }
  });
}
