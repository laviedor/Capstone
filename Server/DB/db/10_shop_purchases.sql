-- ============================================================
-- 10 : 잡화점에서 산 물건 (갱신 주기마다 한 칸에 한 번만 살 수 있게)
--
--  - shop_purchases : 유저가 그 갱신 회차(slot)에 산 칸(idx)
--      slot : 갱신 회차 번호 = floor(UTC 밀리초 / 갱신 주기). 회차가 바뀌면 새 물건이 나오고 다시 살 수 있다
--      idx  : 그 회차 상점의 칸 번호 (0 ~ 7)
--      진열 물건은 서버가 (유저 id, 회차)로 정해서 저장하지 않는다 (data/shop.json)
--  - 지난 회차의 줄은 남아 있어도 쓰지 않는다 (필요하면 지워도 된다)
--
-- 이미 만들어진 DB 에는 자동으로 적용되지 않으므로 직접 한 번 실행한다
-- ============================================================

SET NAMES utf8mb4;

CREATE TABLE shop_purchases (
  user_id    BIGINT UNSIGNED NOT NULL,
  slot       BIGINT          NOT NULL,
  idx        TINYINT UNSIGNED NOT NULL,
  bought_at  DATETIME(3)     NOT NULL DEFAULT CURRENT_TIMESTAMP(3),

  PRIMARY KEY (user_id, slot, idx),
  CONSTRAINT fk_shop_purchases_user FOREIGN KEY (user_id)
    REFERENCES users(id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO schema_version (version, description)
VALUES (9, '잡화점 구매 기록: shop_purchases');
