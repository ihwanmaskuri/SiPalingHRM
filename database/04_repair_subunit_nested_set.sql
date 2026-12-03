/* =====================================================================
   04_repair_subunit_nested_set.sql  (OPSIONAL)
   Memperbaiki lft/rgt/level ohrm_subunit bila nested set rusak, mis. root
   'OrangeHRM' lft=1 rgt=2 sementara unit lain memakai lft/rgt di luar interval root.
   Logika sama dengan OrganizationService.RepairSubunitTreeAsync / tombol
   "Repair structure" di Admin > Organization > Structure:
     - induk = unit level-1 yang intervalnya memuat unit tsb (terdekat);
       tidak ditemukan -> anak root
     - lft/rgt/level ditulis ulang dengan penomoran DFS mulai 1
   Jalankan di db_orangehrm. Aman diulang.
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @s TABLE (id int PRIMARY KEY, lft int, rgt int, lvl int, parent int NULL, seq int NULL);
INSERT @s (id, lft, rgt, lvl) SELECT id, lft, rgt, level FROM orangehrm_db.ohrm_subunit;

DECLARE @root int = (SELECT TOP 1 id FROM @s WHERE lvl = 0 ORDER BY id);
IF @root IS NULL SET @root = (SELECT TOP 1 id FROM @s ORDER BY lft, id);

UPDATE c SET parent = COALESCE(
    (SELECT TOP 1 p.id FROM @s p
      WHERE p.id <> c.id AND p.id <> @root AND p.lvl = c.lvl - 1 AND p.lft < c.lft AND p.rgt > c.rgt
      ORDER BY p.lft DESC), @root)
FROM @s c WHERE c.id <> @root;

-- Penomoran DFS ulang (urut anak berdasarkan lft lama)
DECLARE @stack TABLE (pos int IDENTITY PRIMARY KEY, id int, phase tinyint, lvl int);
DECLARE @out TABLE (id int PRIMARY KEY, lft int, rgt int, lvl int);
DECLARE @counter int = 1, @id int, @phase tinyint, @lvl int, @top int;

INSERT @stack (id, phase, lvl) VALUES (@root, 0, 0);
WHILE EXISTS (SELECT 1 FROM @stack)
BEGIN
    SELECT TOP 1 @top = pos, @id = id, @phase = phase, @lvl = lvl FROM @stack ORDER BY pos DESC;
    DELETE @stack WHERE pos = @top;
    IF @phase = 0
    BEGIN
        INSERT @out (id, lft, lvl) VALUES (@id, @counter, @lvl);
        SET @counter += 1;
        INSERT @stack (id, phase, lvl) VALUES (@id, 1, @lvl);            -- tutup setelah semua anak
        INSERT @stack (id, phase, lvl)                                   -- anak dimasukkan terbalik (stack)
            SELECT id, 0, @lvl + 1 FROM @s WHERE parent = @id ORDER BY lft DESC, id DESC;
    END
    ELSE
    BEGIN
        UPDATE @out SET rgt = @counter WHERE id = @id;
        SET @counter += 1;
    END
END

BEGIN TRAN;
UPDATE u SET lft = o.lft, rgt = o.rgt, level = o.lvl
FROM orangehrm_db.ohrm_subunit u JOIN @out o ON o.id = u.id
WHERE ISNULL(u.lft, -1) <> o.lft OR ISNULL(u.rgt, -1) <> o.rgt OR ISNULL(u.level, -1) <> o.lvl;
SELECT @@ROWCOUNT AS unit_diperbaiki;
COMMIT;

SELECT REPLICATE('    ', level) + name AS struktur, unit_id, lft, rgt, level
FROM orangehrm_db.ohrm_subunit ORDER BY lft;
