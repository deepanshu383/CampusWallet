export class RequestError extends Error {
  constructor(status, code) { super(code); this.status = status; }
}

export function check(valid, status = 400, code = 'invalid_data') {
  if (!valid) throw new RequestError(status, code);
}

export const emptyWallet = () => ({
  guideSeen: false, people: [{ id: 1, name: 'You' }], expenses: [], payments: []
});
const integer = x => Number.isSafeInteger(x) && x > 0;
const label = (s, length) => typeof s === 'string' && s.length > 0 && s.length <= length &&
  s.trim() === s && !/[\u0000-\u001f\u007f]/.test(s) && s.isWellFormed();
const modes = ['Bus','Metro','Auto','Cab','Train','Bike','Other'];
const categories = ['Groceries','Mess','Electricity','Rent','Internet','Other','Travel'];

function validDate(s) {
  if (typeof s !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(s) || s < '0001-01-01') return false;
  const d = new Date(s + 'T00:00:00Z');
  return Number.isFinite(+d) && d.toISOString().slice(0, 10) === s &&
    +d <= Date.now() + 86400000;
}

function person(p) {
  check(integer(p?.id) && p.id <= 2147483647 && label(p.name, 30));
  check(p.id !== 1 || p.name === 'You');
  return { id: p.id, name: p.name };
}

function expense(e, people) {
  check(integer(e?.id) && validDate(e.day) && label(e.title, 80) && categories.includes(e.category));
  check(e.category === 'Travel' ? modes.includes(e.mode) : e.mode === '');
  check(people.has(e.paidBy) && integer(e.total) && e.total <= 999999999);
  check(Array.isArray(e.shares) && e.shares.length && e.shares.length <= people.size);
  const members = new Set();
  let total = 0;
  const shares = e.shares.map(s => {
    check(people.has(s?.personId) && !members.has(s.personId) && integer(s.amount) && s.amount <= e.total);
    members.add(s.personId);
    total += s.amount;
    return { personId: s.personId, amount: s.amount };
  });
  check(total === e.total);
  return { id: e.id, day: e.day, title: e.title, category: e.category, mode: e.mode,
    paidBy: e.paidBy, total, shares };
}

function payment(p, people) {
  check(integer(p?.id) && validDate(p.day) && integer(p.amount));
  check(people.has(p.from) && people.has(p.to) && p.from !== p.to);
  return { id: p.id, day: p.day, from: p.from, to: p.to, amount: p.amount };
}

function unique(items, key) {
  check(new Set(items.map(key)).size === items.length);
}

function validateImport(w) {
  check(Array.isArray(w?.people) && Array.isArray(w.expenses) && Array.isArray(w.payments));
  check(typeof w.guideSeen === 'boolean' && w.people.length <= 1000);
  const people = w.people.map(person);
  const ids = new Set(people.map(x => x.id));
  check(ids.has(1) && ids.size === people.length);
  unique(people, p => p.name.toLowerCase());
  const expenses = w.expenses.map(x => expense(x, ids));
  const payments = w.payments.map(x => payment(x, ids));
  unique(expenses, e => e.id);
  unique(payments, p => p.id);
  return { guideSeen: w.guideSeen, people, expenses, payments };
}

// The account key comes exclusively from the authenticated session. All field paths
// and update operators are server constants. The version check also covers concurrent imports.
export async function changeWallet(accounts, owner, change) {
  const { type, version, id } = change;
  check(Number.isSafeInteger(version) && version >= 0);
  const filter = { _id: owner, version };
  let operation;
  if (type === 'import') {
    filter['wallet.people.1'] = { $exists: false };
    filter['wallet.expenses.0'] = { $exists: false };
    filter['wallet.payments.0'] = { $exists: false };
    operation = { $set: { wallet: validateImport(change.wallet) } };
  } else if (type === 'guide') {
    operation = { $set: { 'wallet.guideSeen': true } };
  } else if (type === 'deleteExpense' || type === 'undoPayment') {
    check(integer(id));
    const path = type === 'deleteExpense' ? 'wallet.expenses' : 'wallet.payments';
    filter[path + '.id'] = id;
    operation = { $pull: { [path]: { id } } };
  } else {
    // Validate references without downloading the user's expense and payment histories.
    const current = await accounts.findOne(filter, { projection: { 'wallet.people': 1 } });
    check(current, 409, 'reload');
    const people = current.wallet.people;
    const ids = new Set(people.map(p => p.id));
    let path, row;
    if (type === 'addPerson' || type === 'renamePerson') {
      path = 'wallet.people';
      row = person(change.person);
      check(row.id !== 1 && (type !== 'addPerson' || people.length < 1000));
      check(!people.some(p => p.id !== row.id && p.name.toLowerCase() === row.name.toLowerCase()));
    } else if (type === 'addExpense' || type === 'editExpense') {
      path = 'wallet.expenses';
      row = expense(change.expense, ids);
    } else {
      check(type === 'addPayment');
      path = 'wallet.payments';
      row = payment(change.payment, ids);
    }
    if (type.startsWith('add')) {
      filter[path + '.id'] = { $ne: row.id };
      operation = { $push: { [path]: row } };
    } else {
      filter[path + '.id'] = row.id;
      operation = { $set: { [path + '.$']: row } };
    }
  }
  const result = await accounts.updateOne(filter, {
    ...operation, $inc: { version: 1 }, $currentDate: { updatedAt: true }
  });
  check(result.modifiedCount === 1, 409, 'reload');
  return { version: version + 1 };
}
