const pool = require('./db');
const catalog = require('./catalog');
const resources = require('./resources');

// 잡화점: 갱신 주기(기본 8시간)마다 진열 물건 8가지가 무작위로 바뀌고, 골드로 산다
//   물건 목록과 가격: data/shop.json { refreshHours, slots, items: [{ id, kind, amount, price, weight }] }
//     kind 'decoration': 장식 아이템 (id = 장식물 건물 종류), 'resource': 자원 (wood, stone)
//     weight: 진열될 가능성 (클수록 자주 나옴)
//   진열 물건은 (유저 id, 갱신 회차)로 정해진다: 같은 회차 안에서는 몇 번을 열어도 같고, 회차가 바뀌면 새로 뽑는다
//   갱신 시각은 모두에게 같다 (UTC 0시부터 refreshHours 마다)
//   한 칸은 회차마다 한 번만 살 수 있다 (shop_purchases). 산 칸은 '품절'
//   서버 기록이 기준이다: 골드가 모자라거나 이미 산 칸이면 거절한다

const raw = catalog.shop;
const PERIOD_MS = Math.max(1, raw.refreshHours ?? 8) * 3600 * 1000;
const SLOTS = Math.max(1, raw.slots ?? 8);

// 쓸 수 있는 물건만 (모르는 장식, 잘못된 값은 뺀다)
const POOL = (raw.items ?? []).filter(item => {
  const ok = typeof item.id === 'string' && Number.isInteger(item.amount) && item.amount > 0
    && Number.isInteger(item.price) && item.price > 0 && (item.weight ?? 1) > 0;
  if (!ok) return false;
  if (item.kind === 'decoration') return catalog.decorations.includes(item.id);
  return item.kind === 'resource' && item.id !== 'gold';
});

const NO_TABLE = 'ER_NO_SUCH_TABLE';
let warned = false;
function missingTable(err) {
  if (err.code !== NO_TABLE) return false;
  if (!warned) {
    warned = true;
    console.warn('[상점] shop_purchases 테이블이 없습니다. DB/db/10_shop_purchases.sql 을 실행해 주세요. (그 전까지 구매는 꺼집니다)');
  }
  return true;
}

// 지금 갱신 회차와 다음 갱신까지 남은 초
function current(now = Date.now()) {
  const slot = Math.floor(now / PERIOD_MS);
  const endsIn = Math.max(1, Math.ceil(((slot + 1) * PERIOD_MS - now) / 1000));
  return { slot, endsIn };
}

// 회차마다 같은 결과를 내는 난수 (mulberry32)
function random(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6D2B79F5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

// 그 유저의 그 회차 진열 물건 [{ idx, id, kind, amount, price }] (가중치를 두고 겹치지 않게 뽑는다)
function stock(userId, slot) {
  const rand = random(Number(userId) * 1000003 + slot * 7919);
  const left = POOL.slice();
  const out = [];
  while (out.length < SLOTS && left.length > 0) {
    const total = left.reduce((sum, item) => sum + (item.weight ?? 1), 0);
    let roll = rand() * total;
    let i = 0;
    for (; i < left.length - 1; i++) {
      roll -= left[i].weight ?? 1;
      if (roll < 0) break;
    }
    const item = left.splice(i, 1)[0];
    out.push({ idx: out.length, id: item.id, kind: item.kind, amount: item.amount, price: item.price });
  }
  return out;
}

// 지금 상점 { endsIn, items: [{ idx, id, kind, amount, price, sold }] }
async function view(userId, now = Date.now()) {
  const { slot, endsIn } = current(now);
  let sold = new Set();
  try {
    const [rows] = await pool.query('SELECT idx FROM shop_purchases WHERE user_id = ? AND slot = ?', [userId, slot]);
    sold = new Set(rows.map(row => row.idx));
  } catch (err) {
    if (!missingTable(err)) throw err;
  }
  return { endsIn, items: stock(userId, slot).map(item => ({ ...item, sold: sold.has(item.idx) })) };
}

// 사기 -> { result: 'ok' | 'unknown'(없는 칸) | 'sold'(이미 삼) | 'poor'(골드 부족) | 'nodb', item }
async function buy(userId, idx, now = Date.now()) {
  const { slot } = current(now);
  const item = stock(userId, slot).find(it => it.idx === idx);
  if (!item) return { result: 'unknown' };

  let conn;
  try {
    conn = await pool.getConnection();
    await conn.beginTransaction();
    try {
      await conn.query('INSERT INTO shop_purchases (user_id, slot, idx) VALUES (?, ?, ?)', [userId, slot, idx]);
    } catch (err) {
      await conn.rollback();
      if (err.code === 'ER_DUP_ENTRY') return { result: 'sold', item };
      if (missingTable(err)) return { result: 'nodb', item };
      throw err;
    }
    if (!await resources.change(conn, userId, { gold: -item.price, [item.id]: item.amount })) {
      await conn.rollback();
      return { result: 'poor', item };
    }
    await conn.commit();
    return { result: 'ok', item };
  } catch (err) {
    if (conn) await conn.rollback().catch(() => {});
    throw err;
  } finally {
    if (conn) conn.release();
  }
}

module.exports = { view, buy, current, stock, SLOTS };
