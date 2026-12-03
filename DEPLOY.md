# Deploy SiPalingHRM ke Production

Panduan ini untuk Windows Server + IIS + SQL Server (sesuai lingkungan pengembangan). Alternatif Linux ada di bagian akhir.

Aplikasi terdiri dari dua situs yang memakai database yang sama:

| Aplikasi | Isi | Contoh URL |
|---|---|---|
| `OrangeHRM.Web` | Aplikasi web (MVC, login cookie) + pengirim email antrian | `https://hrm.perusahaan.id` |
| `OrangeHRM.Api` | REST API (JWT). Dokumentasi Scalar hanya aktif di Development | `https://hrm-api.perusahaan.id` |

## 1. Prasyarat

- Windows Server 2019+ dengan IIS, **.NET 10 Hosting Bundle** (ASP.NET Core Runtime + ASP.NET Core Module).
- SQL Server 2019+ dengan database `db_orangehrm` (schema `orangehrm_db`).
- Sertifikat TLS untuk domain web (dan API bila dipisah).
- SMTP untuk notifikasi email (diisi lewat Admin → Configuration → Email Configuration).

## 2. Database

Jalankan sekali, berurutan (lihat `database/README.md`):

1. `01_patch_tinyint1_to_bit.sql`
2. `02_seed_data.sql` (hanya untuk database baru; file ini tidak ada di git, generate dari dump MySQL)
3. `03_verify_seed.sql` (cek hasil)
4. `05_create_audit_log.sql` (tabel audit log)
5. Opsional: `04_repair_subunit_nested_set.sql` bila struktur organisasi rusak.

**Login SQL khusus aplikasi** (jangan pakai `sa` atau akun admin):

```sql
CREATE LOGIN sipalinghrm_app WITH PASSWORD = '<password-kuat>', CHECK_POLICY = ON;
USE db_orangehrm;
CREATE USER sipalinghrm_app FOR LOGIN sipalinghrm_app WITH DEFAULT_SCHEMA = orangehrm_db;
ALTER ROLE db_datareader ADD MEMBER sipalinghrm_app;
ALTER ROLE db_datawriter ADD MEMBER sipalinghrm_app;
-- aplikasi tidak menjalankan DDL / migrations; tidak perlu db_owner
```

Backup: jadwalkan full backup harian + transaction log sesuai kebijakan; uji restore secara berkala.

## 3. Publish

Dari mesin build (atau ambil artifact CI):

```powershell
dotnet publish OrangeHRM.Web/OrangeHRM.Web.csproj -c Release -o C:\deploy\web
dotnet publish OrangeHRM.Api/OrangeHRM.Api.csproj -c Release -o C:\deploy\api
```

Salin folder hasil publish ke server, mis. `D:\apps\sipalinghrm\web` dan `D:\apps\sipalinghrm\api`.

## 4. Konfigurasi (rahasia lewat environment variable)

`appsettings.Production.json` sengaja berisi nilai kosong; aplikasi **menolak start** bila konfigurasi wajib belum ada.

| Variabel | Web | API | Keterangan |
|---|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | ✔ | ✔ | `Production` |
| `ConnectionStrings__OrangeHRM` | ✔ | ✔ | `Server=SQLHOST;Database=db_orangehrm;User Id=sipalinghrm_app;Password=...;Encrypt=True` |
| `DataProtection__KeysPath` | ✔ | ✔ | Folder permanen kunci enkripsi cookie, mis. `D:\apps\sipalinghrm\keys` (beri hak tulis ke app pool) |
| `Jwt__Key` | | ✔ | Minimal 32 karakter acak; key contoh `DEV-ONLY...` ditolak |
| `Hosting__KnownProxies__0` | opsional | opsional | IP reverse proxy/load balancer bila ada (agar IP & HTTPS asli terbaca) |
| `Hosting__AllowTrustServerCertificate` | opsional | opsional | `true` hanya bila SQL Server belum punya sertifikat tepercaya (mis. di mesin yang sama) |
| `Audit__Enabled` | opsional | opsional | default `true` |
| `Mail__QueueIntervalSeconds` | opsional | | default 60 |

Membuat `Jwt__Key` acak (PowerShell):

```powershell
[Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }) -as [byte[]])
```

Di IIS, isi variabel lewat **Configuration Editor** → `system.webServer/aspNetCore` → `environmentVariables`
(tersimpan di `applicationHost.config`, tidak ikut tertimpa saat deploy ulang), atau set di level app pool.

## 5. IIS

1. Buat **Application Pool** per situs: *.NET CLR version* = **No Managed Code**, *Identity* = ApplicationPoolIdentity
   (atau service account bila memakai Windows Authentication ke SQL Server).
2. Buat **Site** yang menunjuk ke folder publish, binding **https** dengan sertifikat; binding http boleh ada (diarahkan ke https).
3. Hak folder: app pool identity → *Read* ke folder aplikasi, *Modify* ke folder `DataProtection__KeysPath` dan folder log.
4. Batas upload: lampiran/resume maks 1 MB, foto Buzz 2 MB (5 foto). Default IIS `maxAllowedContentLength` (30 MB) sudah cukup.
5. **Hanya satu instance Web** yang menjalankan pengirim email antrian. Bila Web di-scale ke beberapa server,
   biarkan semua instance aktif tetapi pastikan database sama; pengiriman berlapis tidak terjadi karena email ditandai `sent`
   setelah terkirim, namun untuk menghindari duplikasi pada kondisi balapan sebaiknya jalankan satu instance saja.

## 6. HTTPS & keamanan yang sudah aktif

- Production: HSTS + redirect HTTPS, cookie login & antiforgery hanya HTTPS (`Secure`), `SameSite=Lax`.
- Security header: `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`, CSP untuk Web.
- Rate limit login (Web, API, konfirmasi Maintenance): default 10 percobaan/menit per IP (`Hosting__LoginAttemptsPerMinute`).
- Scalar/OpenAPI hanya di Development.
- Kunci Data Protection permanen ⇒ user tidak ter-logout saat app pool recycle.
- Audit log seluruh perubahan data (Admin → Audit Log).

## 7. Verifikasi setelah deploy

- `GET https://<web>/health` → 200 (aplikasi hidup).
- `GET https://<web>/health/ready` → 200 (database terhubung); 503 bila koneksi DB gagal.
- Login sebagai Admin, cek Dashboard, buka Admin → Audit Log (tabel audit harus terdeteksi).
- Admin → Configuration → Email Configuration: kirim test email; cek `ohrm_mail_queue` berstatus `sent`.
- Ganti password user Admin bawaan.

## 8. Upgrade versi

1. Backup database.
2. Jalankan script SQL baru di `database/` (bila ada) sesuai urutan.
3. Hentikan site (atau taruh `app_offline.htm`), timpa folder publish, start lagi.
4. Cek `/health/ready` dan login.

## 9. Log

Log ASP.NET Core ke stdout; di IIS aktifkan `stdoutLogEnabled="true"` di `web.config` hasil publish saat troubleshooting
(`.\logs\stdout`), lalu matikan lagi. Untuk produksi jangka panjang, kirim log ke Windows Event Log / layanan log terpusat.

## 10. Alternatif Linux (systemd + nginx)

```bash
dotnet publish OrangeHRM.Web -c Release -o /opt/sipalinghrm/web
# /etc/systemd/system/sipalinghrm-web.service
[Service]
WorkingDirectory=/opt/sipalinghrm/web
ExecStart=/usr/bin/dotnet OrangeHRM.Web.dll --urls http://127.0.0.1:5050
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=ConnectionStrings__OrangeHRM=...
Environment=DataProtection__KeysPath=/var/lib/sipalinghrm/keys
Environment=Hosting__KnownProxies__0=127.0.0.1
Restart=always
User=sipalinghrm
```

nginx melakukan terminasi TLS dan meneruskan ke `127.0.0.1:5050` dengan header `X-Forwarded-For`/`X-Forwarded-Proto`.
Catatan: di Linux, mode email `sendmail` tetap tidak didukung (gunakan SMTP).
