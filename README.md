# SiPalingHRM

Re-engineering **OrangeHRM 5.9 (PHP/MySQL)** ke **ASP.NET Core (.NET 10) + EF Core + SQL Server**.
Aplikasi memakai database OrangeHRM yang sudah dimigrasi (`db_orangehrm`, schema `orangehrm_db`) apa adanya,
sehingga data dan akun user (password bcrypt) dari instalasi PHP tetap bisa dipakai.

## Struktur

| Project | Isi |
|---|---|
| `OrangeHRM.Entities` | Entity POCO yang dipetakan ke tabel OrangeHRM (`[Table]`/`[Column]` snake_case) |
| `OrangeHRM.Data` | `OrangeHRMContext` (EF Core SqlServer, default schema `orangehrm_db`) |
| `OrangeHRM.Core` | Business service (async + DI): Auth, Employee, Leave, Attendance, Performance, Recruitment, Payroll, Admin, Dashboard |
| `OrangeHRM.Web` | ASP.NET Core MVC (Razor, Bootstrap 5), login cookie, role Admin vs ESS |
| `OrangeHRM.Api` | REST API + JWT Bearer; dokumentasi interaktif **Scalar** di `/scalar` (Development) |
| `OrangeHRM.Tests` | Unit test xUnit + EF Core InMemory |
| `database/` | Script migrasi data MySQL → SQL Server (lihat `database/README.md`) |

Versi paket NuGet diatur terpusat di `Directory.Packages.props`; target framework di `Directory.Build.props`.

## Prasyarat

- .NET SDK 10
- SQL Server dengan database `db_orangehrm` yang sudah dijalankan script `database/01` dan `database/02`

## Menjalankan

```powershell
dotnet restore
dotnet build
dotnet test

# Web MVC  -> http://localhost:5050
dotnet run --project OrangeHRM.Web

# Web API  -> http://localhost:5060/scalar  (dokumentasi Scalar; OpenAPI JSON: /openapi/v1.json)
dotnet run --project OrangeHRM.Api
```

Login memakai user OrangeHRM yang sudah ada, mis. `Admin` dengan password yang dibuat saat instalasi OrangeHRM PHP.

### Connection string

Default di `appsettings.json` kedua project:

```
Server=localhost;Database=db_orangehrm;Trusted_Connection=True;TrustServerCertificate=True
```

Ubah bila nama server/instance berbeda (mis. `Server=LAPTOP-BBFIQFVE\SQLEXPRESS`), atau timpa tanpa mengubah file:

```powershell
dotnet user-secrets init --project OrangeHRM.Web
dotnet user-secrets set "ConnectionStrings:OrangeHRM" "Server=...;Database=db_orangehrm;Trusted_Connection=True;TrustServerCertificate=True" --project OrangeHRM.Web
```

### JWT (API)

`Jwt:Key` wajib minimal 32 karakter. Untuk Development sudah ada key contoh di `appsettings.Development.json`;
untuk environment lain set lewat user-secrets / environment variable `Jwt__Key`.
Contoh request ada di `OrangeHRM.Api/OrangeHRM.Api.http`.

### Dokumentasi API (Scalar)

Buka `http://localhost:5060/scalar` (hanya aktif di environment Development).
1. Jalankan **POST /api/auth/login** dari Scalar, salin `accessToken` dari response.
2. Klik bagian **Authentication** → scheme **Bearer** → tempel token.
3. Semua request berikutnya otomatis membawa header `Authorization: Bearer ...`.

## Test & CI

- Unit test (EF InMemory): `dotnet test OrangeHRM.Tests`.
- Test integrasi ke SQL Server sungguhan: set environment variable `ORANGEHRM_TEST_DB` (connection string ke database
  ber-skema `orangehrm_db`), lalu `dotnet test OrangeHRM.IntegrationTests`. Tanpa variabel itu semua test di-skip.
  Isinya: kecocokan model EF ↔ skema (tabel, kolom, panjang, nullability), query 1 baris dari setiap entity, dan skenario
  service (permission, timesheet, cuti) di dalam transaksi yang selalu di-rollback, jadi data tidak berubah.
- CI: `.github/workflows/ci.yml` (build, unit test, test integrasi bila secret `ORANGEHRM_TEST_DB` diisi).

## Audit log

Setiap INSERT/UPDATE/DELETE lewat aplikasi dicatat ke `orangehrm_db.app_audit_log` (user, waktu, IP, kolom yang berubah;
nilai password/secret/isi file disamarkan). Buat tabelnya sekali dengan `database/05_create_audit_log.sql`; selama tabel
belum ada audit otomatis nonaktif. Matikan dengan `Audit:Enabled=false`. Lihat di **Admin → Audit Log** (khusus Admin).

## Hak akses

| Role (`ohrm_user_role`) | Web |
|---|---|
| Admin | Semua menu: PIM, Leave (approve/reject), Attendance (semua employee), Performance, Recruitment, Payroll, Admin |
| Lainnya (ESS, dst.) | Dashboard, My Info, Leave milik sendiri, Attendance sendiri, Performance review sendiri |

## Setelah login pertama

Data awal OrangeHRM tidak berisi job title maupun leave type. Tambahkan dulu di menu **Admin** sebelum memakai
fitur Leave dan Performance (employee perlu punya Job Title untuk dibuat review).

## Catatan & batasan saat ini

- Skema database dikelola oleh script SQL di `database/`, **bukan** EF Migrations (aplikasi tidak memanggil `Migrate()`).
- Cuti: weekend dari `ohrm_work_week` dan libur dari `ohrm_holiday` otomatis tidak dihitung; saldo/entitlement cuti belum divalidasi.
- Gaji (`ebsal_basic_salary`) disimpan sebagai teks angka; bila fitur enkripsi OrangeHRM pernah aktif, nilai lama tampil "(encrypted)".
- Belum dimigrasi: manajemen user & role, data-group permission OrangeHRM, laporan, claim, buzz, time sheet/project, upload attachment.
