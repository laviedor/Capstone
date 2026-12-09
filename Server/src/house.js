const pool = require('./db');
const catalog = require('./catalog');
const resources = require('./resources');

// 내 집 업그레이드 (1 ~ 4단계)
//   단계마다 비용과 수확량: data/house.json { levels: [{ level, name, cost, harvest }] } (서버에서 직접 고치는 파일)
//     클라이언트 HouseUpgrade.cs 의 표와 같게 유지한다
//   지금 단계는 inventory 에 'house_level' 아이템으로 저장한다 (개수 = 단계 - 1, 새 테이블 없음)
//   재화 알림(res)에도 함께 가므로 클라이언트가 내 집 단계를 안다
//   내 집(player_house) 수확량은 그 마을 주인의 단계를 따른다 (harvest.js)

const ITEM = 'house_level';
const HOUSE = 'player_house';
const LEVELS = (catalog.house.levels ?? []).slice().sort((a, b) => a.level - b.level);
const MAX = LEVELS.length || 1;

const levelInfo = level => LEVELS.find(l => l.level === level) ?? LEVELS[0];

// 그 유저의 집 단계 (1 ~ MAX)
async function level(userId, conn = pool) {
  if (!userId) return 1;
  const [rows] = await conn.query('SELECT count FROM inventory WHERE user_id = ? AND item_id = ?', [userId, ITEM]);
  const extra = rows.length ? rows[0].count : 0;
  return Math.min(MAX, 1 + extra);
}

// 그 단계에서 내 집이 한 번 수확할 때 받는 양
function harvestFor(lv) {
  return levelInfo(lv)?.harvest ?? catalog.get(HOUSE)?.harvest ?? {};
}

// 업그레이드 -> { result: 'ok' | 'max'(최고 단계) | 'poor'(자원 부족), level }
async function upgrade(userId) {
  const conn = await pool.getConnection();
  try {
    await conn.beginTransaction();
    // FOR UPDATE: 동시에 두 번 눌러도 한 단계만 오르게
    const [rows] = await conn.query(
      'SELECT count FROM inventory WHERE user_id = ? AND item_id = ? FOR UPDATE', [userId, ITEM],
    );
    const current = Math.min(MAX, 1 + (rows.length ? rows[0].count : 0));
    if (current >= MAX) {
      await conn.rollback();
      return { result: 'max', level: current };
    }
    const next = levelInfo(current + 1);
    const deltas = { [ITEM]: 1 };
    for (const [item, n] of Object.entries(next.cost ?? {})) deltas[item] = -n;
    if (!await resources.change(conn, userId, deltas)) {
      await conn.rollback();
      return { result: 'poor', level: current };
    }
    await conn.commit();
    return { result: 'ok', level: current + 1, name: next.name };
  } catch (err) {
    await conn.rollback();
    throw err;
  } finally {
    conn.release();
  }
}

module.exports = { level, harvestFor, upgrade, ITEM, HOUSE, MAX };
