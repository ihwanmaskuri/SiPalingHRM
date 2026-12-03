# Database: MySQL (OrangeHRM 5.9) → SQL Server

Target: database `db_orangehrm`, schema **`orangehrm_db`** (bukan `dbo`).

| Urutan | File | Fungsi |
|---|---|---|
| 01 | `01_patch_tinyint1_to_bit.sql` | 48 kolom boolean MySQL `tinyint(1)` (terkonversi jadi `smallint`) → `bit`. Default constraint dipertahankan. Idempotent. |
| 02 | `02_seed_data.sql` | Data awal OrangeHRM: 55 tabel, 15.351 baris (config, user Admin, menu, screen, role/permission, i18n, negara, mata uang, dll). Re-runnable. File UTF-16. |
| 03 | `03_verify_seed.sql` | Cek jumlah baris per tabel vs dump MySQL + status FK. |
| 04 | `04_repair_subunit_nested_set.sql` | (Opsional) Perbaiki `lft/rgt/level` struktur organisasi `ohrm_subunit` yang rusak. Sama dengan tombol *Repair structure* di Admin → Organization → Structure. |
| 05 | `05_create_audit_log.sql` | Tabel audit log SiPalingHRM (`app_audit_log`). Idempotent. Tanpa tabel ini audit nonaktif. |

> `02_seed_data.sql` **tidak di-commit** (berisi hash password Admin & secret OAuth instalasi). Buat ulang dengan
> perintah di bagian *Generate ulang* di bawah.

Prasyarat: skema 171 tabel sudah dibuat di `db_orangehrm` (sudah ada).

## Cara menjalankan

SSMS: buka file sesuai urutan lalu Execute (pastikan database aktif `db_orangehrm`).

sqlcmd:
```
sqlcmd -S LAPTOP-BBFIQFVE -E -d db_orangehrm -i 01_patch_tinyint1_to_bit.sql
sqlcmd -S LAPTOP-BBFIQFVE -E -d db_orangehrm -i 02_seed_data.sql
sqlcmd -S LAPTOP-BBFIQFVE -E -d db_orangehrm -i 03_verify_seed.sql
```

## Generate ulang 02/03 dari dump MySQL

```
python tools/gen_seed_mssql.py ../../../orangehrm-5.9/orangehrm.sql . orangehrm_db
```

Konversi yang dilakukan generator: escape string MySQL (`\'`, `\\`, `\n`, `\"`) → literal `N'...'`;
string untuk kolom BLOB → literal hex `0x..`; tanggal `0000-00-00` → `NULL`; `IDENTITY_INSERT` otomatis
untuk tabel identity; batch maks 500 baris/INSERT; FK dinonaktifkan selama load lalu diaktifkan `WITH CHECK`;
identity di-reseed bila lebih kecil dari `MAX(id)`.

## Catatan untuk aplikasi .NET

- Login awal: user `Admin`, password hash bcrypt `$2y$12$...` dari instalasi PHP → verifikasi pakai `BCrypt.Net-Next`.
- EF Core: set `modelBuilder.HasDefaultSchema("orangehrm_db")` atau `[Table("...", Schema = "orangehrm_db")]`.
- Kolom `bit` → `bool`; kolom `tinyint` biasa (mis. `ohrm_work_week.mon`, `ohrm_menu_item.level`) tetap numerik.
