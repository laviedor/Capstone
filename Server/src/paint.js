const pool = require('./db');
const resources = require('./resources');
const crafting = require('./crafting');

// 페인팅: 대장간에서 만든 페인트붓으로 내 집, 대장간, 잡화점의 지붕 색을 바꾼다
//   색은 번호(0 = 원래 색, 1~8 = 클라이언트 BuildingPaint.Colors 순서)로, 건물 종류마다 하나씩 저장한다
//   inventory 에 'paint_<건물 id>' 아이템으로 둔다 (개수 = 색 번호, 새 테이블 없음 → DB 마이그레이션 필요 없음)
//   마을 주인의 색이 그 마을에 들어온 모든 사람에게 보인다 (worlds.js 의 world 정보 paint, 바뀌면 paint 알림)

const BRUSH = 'paintbrush';
const BUILDINGS = ['player_house', 'blacksmith', 'market_shop'];
const COLORS = 9; // 0 ~ 8
const ITEMS = BUILDINGS.map(id => 'paint_' + id);

// 그 유저의 색 [집, 대장간, 잡화점]
async function list(userId) {
  if (!userId) return BUILDINGS.map(() => 0);
  const [rows] = await pool.query(
    'SELECT item_id, count FROM inventory WHERE user_id = ? AND item_id IN (?)', [userId, ITEMS],
  );
  const by = Object.fromEntries(rows.map(r => [r.item_id, r.count]));
  return ITEMS.map(item => Math.min(COLORS - 1, Math.max(0, by[item] ?? 0)));
}

// 칠하기 -> 'ok' | 'nobrush'(붓 없음) | 'bad'(칠할 수 없는 건물이나 색)
async function set(userId, building, color) {
  if (!BUILDINGS.includes(building) || !Number.isInteger(color) || color < 0 || color >= COLORS) return 'bad';
  if (!await crafting.has(userId, BRUSH)) return 'nobrush';
  const item = 'paint_' + building;
  const conn = await pool.getConnection();
  try {
    await conn.beginTransaction();
    const [rows] = await conn.query(
      'SELECT count FROM inventory WHERE user_id = ? AND item_id = ? FOR UPDATE', [userId, item],
    );
    const current = rows.length ? rows[0].count : 0;
    if (color !== current) await resources.change(conn, userId, { [item]: color - current });
    await conn.commit();
    return 'ok';
  } catch (err) {
    await conn.rollback();
    throw err;
  } finally {
    conn.release();
  }
}

module.exports = { list, set, BRUSH, BUILDINGS, COLORS, ITEMS };
