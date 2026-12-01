#!/usr/bin/env python3
"""
Konversi data (INSERT) dari dump MySQL OrangeHRM (phpMyAdmin) ke T-SQL SQL Server.

Pemakaian:
  python gen_seed_mssql.py <orangehrm.sql> <output_dir> [schema]

Hasil:
  02_seed_data.sql          -> UTF-16 LE (BOM), aman untuk karakter unicode
  03_verify_seed.sql        -> cek jumlah baris per tabel vs dump MySQL
"""
import re, sys, os
from collections import OrderedDict

SRC = sys.argv[1]
OUT = sys.argv[2]
SCHEMA = sys.argv[3] if len(sys.argv) > 3 else "orangehrm_db"
CHUNK = 500  # SQL Server: maks 1000 baris per INSERT ... VALUES

ESC = {'0': '\x00', "'": "'", '"': '"', 'b': '\b', 'n': '\n', 'r': '\r',
       't': '\t', 'Z': '\x1a', '\\': '\\', '%': '\\%', '_': '\\_'}

def parse_values(s, i):
    """Parse '(v,v,..),(..);' mulai index i. Return (rows, index setelah ';')."""
    rows, n = [], len(s)
    while True:
        while s[i] in ' \t\r\n,': i += 1
        if s[i] == ';': return rows, i + 1
        assert s[i] == '(', s[i:i+50]
        i += 1; row = []
        while True:
            while s[i] in ' \t\r\n': i += 1
            ch = s[i]
            if ch == "'":
                i += 1; buf = []
                while True:
                    ch = s[i]
                    if ch == '\\':
                        buf.append(ESC.get(s[i+1], s[i+1])); i += 2
                    elif ch == "'":
                        if s[i+1] == "'": buf.append("'"); i += 2
                        else: i += 1; break
                    else:
                        buf.append(ch); i += 1
                row.append(('s', ''.join(buf)))
            else:
                m = re.compile(r"[^,)\s]+").match(s, i)
                tok = m.group(0); i = m.end()
                if tok.upper() == 'NULL': row.append(('n', None))
                elif re.fullmatch(r"0x[0-9A-Fa-f]*", tok): row.append(('x', tok))
                elif re.fullmatch(r"-?\d+(\.\d+)?([eE][-+]?\d+)?", tok): row.append(('d', tok))
                else: raise ValueError("Token tak dikenal: " + tok)
            while s[i] in ' \t\r\n': i += 1
            if s[i] == ',': i += 1; continue
            if s[i] == ')': i += 1; break
        rows.append(row)

def lit(v, binary=False):
    k, x = v
    if k == 'n': return 'NULL'
    if k in ('d', 'x'): return x
    if binary:  # kolom BLOB/BINARY MySQL -> varbinary: string ditulis sebagai literal hex
        return '0x' + x.encode('utf-8', 'surrogateescape').hex().upper()
    if x in ('0000-00-00', '0000-00-00 00:00:00'): return 'NULL'
    x = x.replace("'", "''").replace('\x00', "' + NCHAR(0) + N'")
    return "N'" + x + "'"

def main():
    s = open(SRC, encoding='utf-8').read()
    # kolom biner (blob/binary) per tabel dari CREATE TABLE
    bincols = {}
    for m in re.finditer(r"CREATE TABLE `(\w+)` \((.*?)\n\)", s, re.S):
        bincols[m.group(1)] = {c.group(1) or c.group(2) for c in re.finditer(
            r"^\s*`(\w+)` (?:tiny|medium|long)?blob|^\s*`(\w+)` (?:var)?binary", m.group(2), re.M)}
    data = OrderedDict()   # table -> (cols, rows)
    for m in re.finditer(r"^INSERT INTO `(\w+)` \(([^)]*)\) VALUES\s*", s, re.M):
        t = m.group(1)
        cols = [c.strip().strip('`') for c in m.group(2).split(',')]
        rows, _ = parse_values(s, m.end())
        if t in data:
            assert data[t][0] == cols, t
            data[t][1].extend(rows)
        else:
            data[t] = (cols, rows)

    Q = lambda n: '[' + n.replace(']', ']]') + ']'
    out = []
    w = out.append
    w("/* =====================================================================")
    w("   02_seed_data.sql  (AUTO-GENERATED oleh tools/gen_seed_mssql.py)")
    w("   Sumber : orangehrm.sql (dump MySQL 8 / phpMyAdmin)")
    w(f"   Target : schema [{SCHEMA}] pada db_orangehrm (SQL Server)")
    w(f"   Isi    : {len(data)} tabel, {sum(len(r) for _, r in data.values())} baris")
    w("   Catatan:")
    w("   - Jalankan SETELAH 01_patch_tinyint1_to_bit.sql")
    w("   - Re-runnable: data di tabel-tabel ini dihapus dulu lalu diisi ulang")
    w("   - FK dinonaktifkan selama load, lalu diaktifkan lagi WITH CHECK")
    w("   - File UTF-16 LE (BOM) agar karakter i18n tidak rusak")
    w("   ===================================================================== */")
    w("SET NOCOUNT ON;\nSET XACT_ABORT ON;\nSET QUOTED_IDENTIFIER ON;\n")
    w("DECLARE @sql nvarchar(max);")
    w("-- 1) Nonaktifkan semua FK di schema")
    w("SELECT @sql = STRING_AGG(CAST(N'ALTER TABLE ' AS nvarchar(max)) + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) + N' NOCHECK CONSTRAINT ALL;', CHAR(10))")
    w(f"FROM sys.tables t WHERE SCHEMA_NAME(t.schema_id) = N'{SCHEMA}';")
    w("EXEC (@sql);\n")
    w("BEGIN TRAN;\n")
    for t, (cols, rows) in data.items():
        full = f"{Q(SCHEMA)}.{Q(t)}"
        collist = ', '.join(Q(c) for c in cols)
        w(f"-- ---------------------------------------------------------------- {t} ({len(rows)} baris)")
        w(f"DELETE FROM {full};")
        w(f"IF OBJECTPROPERTY(OBJECT_ID(N'{full}'), 'TableHasIdentity') = 1 SET IDENTITY_INSERT {full} ON;")
        for k in range(0, len(rows), CHUNK):
            part = rows[k:k+CHUNK]
            w(f"INSERT INTO {full} ({collist}) VALUES")
            isbin = [c in bincols.get(t, set()) for c in cols]
            w(',\n'.join('(' + ', '.join(lit(v, b) for v, b in zip(r, isbin)) + ')' for r in part) + ';')
        w(f"IF OBJECTPROPERTY(OBJECT_ID(N'{full}'), 'TableHasIdentity') = 1 SET IDENTITY_INSERT {full} OFF;\n")
    w("COMMIT;\n")
    w("-- 1a) Pastikan identity seed >= MAX(id) agar insert berikutnya tidak bentrok PK")
    w("DECLARE @t sysname, @c sysname, @mx bigint, @q nvarchar(max);")
    w("DECLARE ic CURSOR LOCAL FAST_FORWARD FOR SELECT t.name, c.name FROM sys.identity_columns c")
    w(f"  JOIN sys.tables t ON t.object_id = c.object_id WHERE SCHEMA_NAME(t.schema_id) = N'{SCHEMA}';")
    w("OPEN ic; FETCH NEXT FROM ic INTO @t, @c;")
    w("WHILE @@FETCH_STATUS = 0")
    w("BEGIN")
    w(f"    SET @q = N'SELECT @m = MAX(' + QUOTENAME(@c) + N') FROM {Q(SCHEMA)}.' + QUOTENAME(@t);")
    w("    EXEC sp_executesql @q, N'@m bigint OUTPUT', @m = @mx OUTPUT;")
    w(f"    IF @mx IS NOT NULL AND IDENT_CURRENT(N'{SCHEMA}.' + @t) < @mx")
    w(f"    BEGIN SET @q = N'DBCC CHECKIDENT (N''{SCHEMA}.' + @t + N''', RESEED, ' + CAST(@mx AS nvarchar(30)) + N') WITH NO_INFOMSGS;'; EXEC (@q); END")
    w("    FETCH NEXT FROM ic INTO @t, @c;")
    w("END")
    w("CLOSE ic; DEALLOCATE ic;\n")
    w("-- 2) Aktifkan kembali FK + validasi data terhadap constraint")
    w("SELECT @sql = STRING_AGG(CAST(N'ALTER TABLE ' AS nvarchar(max)) + QUOTENAME(SCHEMA_NAME(t.schema_id)) + N'.' + QUOTENAME(t.name) + N' WITH CHECK CHECK CONSTRAINT ALL;', CHAR(10))")
    w(f"FROM sys.tables t WHERE SCHEMA_NAME(t.schema_id) = N'{SCHEMA}';")
    w("EXEC (@sql);\n")
    w(f"SELECT N'Seed selesai' AS status, {len(data)} AS tabel, {sum(len(r) for _, r in data.values())} AS baris_diharapkan;")
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, '02_seed_data.sql'), 'w', encoding='utf-16') as f:
        f.write('\n'.join(out) + '\n')

    v = ["/* 03_verify_seed.sql (AUTO-GENERATED) - bandingkan jumlah baris MSSQL vs dump MySQL */",
         "SET NOCOUNT ON;", "DECLARE @e TABLE (t sysname, expected int);", "INSERT @e VALUES"]
    v.append(',\n'.join(f"(N'{t}', {len(r)})" for t, (_, r) in data.items()) + ';')
    v += ["DECLARE @r TABLE (t sysname, actual int);",
          "INSERT @r SELECT t.name, SUM(p.rows) FROM sys.tables t JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0,1)",
          f"WHERE SCHEMA_NAME(t.schema_id) = N'{SCHEMA}' GROUP BY t.name;",
          "SELECT e.t AS tabel, e.expected, ISNULL(r.actual,0) AS actual, CASE WHEN e.expected = ISNULL(r.actual,0) THEN 'OK' ELSE 'MISMATCH' END AS hasil",
          "FROM @e e LEFT JOIN @r r ON r.t = e.t ORDER BY hasil DESC, e.t;",
          f"SELECT COUNT(*) AS fk_tidak_trusted FROM sys.foreign_keys WHERE SCHEMA_NAME(schema_id) = N'{SCHEMA}' AND (is_disabled = 1 OR is_not_trusted = 1);"]
    with open(os.path.join(OUT, '03_verify_seed.sql'), 'w', encoding='utf-8') as f:
        f.write('\n'.join(v) + '\n')
    for t, (_, r) in data.items(): print(f"{t}: {len(r)}")
    print("TOTAL", len(data), sum(len(r) for _, r in data.values()))

main()
