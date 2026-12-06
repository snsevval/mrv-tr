# MRV-TR — Gemi Kaynaklı Sera Gazı Emisyonları İzleme/Raporlama/Doğrulama Platformu

 MRV-TR yazılım platformunun

## Teknoloji
- **ASP.NET Core (C#)** — modüler monolit (Domain / Application / Infrastructure / Web)
- **Entity Framework Core** + **PostgreSQL** (Docker)
- **ASP.NET Core Identity** + policy-based yetkilendirme (kurum + ilişki + kapsam + belge durumu)
- Razor (MVC) arayüz · TR/EN localization · Serilog · xUnit + Testcontainers

## Geliştirme ortamı
```bash
# 1) Veritabanını başlat
docker compose up -d

# 2) Uygulamayı çalıştır
cd src/MrvTr.Web
dotnet run

# 3) Testler
cd src
dotnet test
```

## Yapı
- `src/` — .NET çözümü (`MrvTr.sln`)
- `index.html` — eski tek dosyalık prototip (UI/stil referansı; Vercel demosu: https://mrv-tr.vercel.app)
- `docker-compose.yml` — yerel PostgreSQL
- `deploy/` — sunucu kurulumu (Linux + Docker + Tailscale): adım adım anlatım `deploy/KURULUM.md`

> Kapsam: önce çekirdek (ilk sürüm) · Rejimler: MRV + ETS + DCS · Rol adları: işlevsel (AK-02 açık karar).
