using MrvTr.Domain;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MrvTr.Infrastructure.Persistence;

namespace MrvTr.Tests;

/// <summary>
/// Emisyon Raporu yaşam döngüsü uçtan uca (rapor Tablo 57, S1–S14; YG-049…059): üç taraf aynı belgede
/// farklı yetkiyle çalışır; gönderimde içerik kilitlenir; düzeltme n+1 revizyonu açar (bir kez);
/// listelenmeyen/izinsiz geçiş reddedilir ama olay günlüğüne kaydedilir.
/// </summary>
public class EmissionReportApiTests(PostgresApiFactory factory) : IClassFixture<PostgresApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web);

    private async Task<HttpClient> LoginAsync(string user)
    {
        var c = factory.CreateClient();
        (await c.PostAsJsonAsync("/api/auth/login", new { username = user, password = DbSeeder.DefaultPassword }))
            .EnsureSuccessStatusCode();
        return c;
    }

    private sealed record ReportDto(Guid Id, string Imo, string Regime, int Period, int Revision,
        string Status, decimal Total, bool Editable, string[] AvailableTriggers, EventDto[] Events);
    private sealed record EventDto(string From, string To, string Trigger, string StepCode, int RevisionAfter,
        string ActorOrgType, bool Rejected);

    private static Task<HttpResponseMessage> Tr(HttpClient c, Guid id, string trigger) =>
        c.PostAsJsonAsync($"/api/emission-reports/{id}/transition", new { trigger, note = "Test note" });

    [Fact]
    public async Task Full_S1_S14_lifecycle_with_lock_revision_bump_and_recorded_rejections()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var idare = await LoginAsync("idare");

        // S1: oluştur (9308182 MRV 2026) → Taslak, revizyon 1, düzenlenebilir
        var createResp = await sirket.PostAsJsonAsync("/api/emission-reports",
            new { imo = "9308182", regime = "Mrv", period = 2026 });
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var r = await createResp.Content.ReadFromJsonAsync<ReportDto>(J);
        var id = r!.Id;
        Assert.Equal("Taslak", r.Status);
        Assert.Equal(1, r.Revision);
        Assert.True(r.Editable);

        // İzinsiz aktör: şirket doğrulayamaz → 403 + kayıt
        Assert.Equal(HttpStatusCode.Forbidden, (await Tr(sirket, id, "Dogrula")).StatusCode);

        // S2: gönder → Gönderildi, içerik KİLİTLİ
        var submitted = await (await Tr(sirket, id, "Gonder")).Content.ReadFromJsonAsync<ReportDto>(J);
        Assert.Equal("Gonderildi", submitted!.Status);
        Assert.False(submitted.Editable);

        // İzinsiz durum: doğrulanmadan Komisyon'a sun → 409 + kayıt (YG-051)
        Assert.Equal(HttpStatusCode.Conflict, (await Tr(sirket, id, "IdareyeSun")).StatusCode);

        // S3: doğrulamaya al → Doğrulamada
        Assert.Equal("Dogrulamada", (await (await Tr(dogrulayici, id, "DogrulamayaBasla")).Content.ReadFromJsonAsync<ReportDto>(J))!.Status);

        // S4: düzeltme iste → DüzeltmeIstendi, revizyon 2 (n+1), yeniden düzenlenebilir
        var corr = await (await Tr(dogrulayici, id, "DuzeltmeIste")).Content.ReadFromJsonAsync<ReportDto>(J);
        Assert.Equal("DuzeltmeIstendi", corr!.Status);
        Assert.Equal(2, corr.Revision);
        Assert.True(corr.Editable);

        // S2 (tekrar): düzeltmeyi gönder → Gönderildi (revizyon 2 korunur)
        var resub = await (await Tr(sirket, id, "Gonder")).Content.ReadFromJsonAsync<ReportDto>(J);
        Assert.Equal("Gonderildi", resub!.Status);
        Assert.Equal(2, resub.Revision);

        // S3 → S6: doğrulamaya al, doğrula → Doğrulandı
        await Tr(dogrulayici, id, "DogrulamayaBasla");
        Assert.Equal("Dogrulandi", (await (await Tr(dogrulayici, id, "Dogrula")).Content.ReadFromJsonAsync<ReportDto>(J))!.Status);

        // S9: idareye sun → İdareyeSunuldu
        Assert.Equal("IdareyeSunuldu", (await (await Tr(sirket, id, "IdareyeSun")).Content.ReadFromJsonAsync<ReportDto>(J))!.Status);
        // idare, kendisine sunulmuş raporun bulgularını okur; ekleyemez
        Assert.Equal(HttpStatusCode.OK, (await idare.GetAsync($"/api/emission-reports/{id}/findings")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await idare.PostAsJsonAsync($"/api/emission-reports/{id}/findings",
            new { finding = "Misstatement", status = "Open", description = "x" })).StatusCode);

        // S10/S11: ek bilgi iste (idare) / yanıtla (şirket) → durum DEĞİŞMEZ
        Assert.Equal("IdareyeSunuldu", (await (await Tr(idare, id, "EkBilgiIste")).Content.ReadFromJsonAsync<ReportDto>(J))!.Status);
        Assert.Equal("IdareyeSunuldu", (await (await Tr(sirket, id, "EkBilgiYanitla")).Content.ReadFromJsonAsync<ReportDto>(J))!.Status);

        // S13: idari karar → İdariKararVerildi
        var decided = await (await Tr(idare, id, "IdariKararVer")).Content.ReadFromJsonAsync<ReportDto>(J);
        Assert.Equal("IdariKararVerildi", decided!.Status);

        // İzinsiz durum: ikinci kez karar → 409
        Assert.Equal(HttpStatusCode.Conflict, (await Tr(idare, id, "IdariKararVer")).StatusCode);

        // Denetim izi (idare görür): S-kodlu başarılı zincir + revizyon artışı + reddedilen denemeler
        var final = await idare.GetFromJsonAsync<ReportDto>($"/api/emission-reports/{id}", J);
        var okSteps = final!.Events.Where(e => !e.Rejected).Select(e => e.StepCode).ToArray();
        Assert.Contains("S2", okSteps);
        Assert.Contains("S4", okSteps);
        Assert.Contains("S6", okSteps);
        Assert.Contains("S9", okSteps);
        Assert.Contains("S13", okSteps);
        Assert.Contains(final.Events, e => !e.Rejected && e.Trigger == "DuzeltmeIste" && e.RevisionAfter == 2);
        Assert.True(final.Events.Count(e => e.Rejected) >= 2);
    }

    [Fact]
    public async Task Verifier_follows_draft_and_authority_sees_only_submitted()
    {
        var sirket = await LoginAsync("sirket");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2026 });
        var id = (await create.Content.ReadFromJsonAsync<ReportDto>(J))!.Id;

        // Taslakken: atanmış doğrulayıcı takip eder (THETIS) ama işlem yapamaz; idare göremez
        var dogrulayici = await LoginAsync("dogrulayici");
        var idare = await LoginAsync("idare");
        Assert.Equal(HttpStatusCode.OK, (await dogrulayici.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Tr(dogrulayici, id, "Dogrula")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await idare.GetAsync($"/api/emission-reports/{id}")).StatusCode);

        // Gönderilince: doğrulayıcı görür (9126742 MRV atanmış), idare hâlâ göremez (sunulmadı)
        await Tr(sirket, id, "Gonder");
        Assert.Equal(HttpStatusCode.OK, (await dogrulayici.GetAsync($"/api/emission-reports/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await idare.GetAsync($"/api/emission-reports/{id}")).StatusCode);
    }

    /// <summary>THETIS "Misstatements or Non-conformities": şirket ve atanmış doğrulayıcı bulgu ekler / kapatır; idare göremez.</summary>
    [Fact]
    public async Task Company_and_verifier_log_findings_on_a_report()
    {
        var sirket = await LoginAsync("sirket");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2023 });
        var id = (await create.Content.ReadFromJsonAsync<ReportDto>(J))!.Id;
        var dogrulayici = await LoginAsync("dogrulayici");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/findings",
            new { finding = "Misstatement", status = "Open" })).StatusCode);
        var add = await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/findings",
            new { finding = "NonConformity", regulationReference = "Art. 11", status = "Open", description = "Fuel BDN missing for voyage 12" });
        add.EnsureSuccessStatusCode();
        var f = System.Text.Json.JsonDocument.Parse(await add.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(1, f.GetProperty("number").GetInt32());
        (await sirket.PutAsJsonAsync($"/api/emission-reports/{id}/findings/{f.GetProperty("id").GetString()}",
            new { finding = "NonConformity", regulationReference = "Art. 11", status = "Closed", description = "BDN uploaded" })).EnsureSuccessStatusCode();
        var list = System.Text.Json.JsonDocument.Parse(await sirket.GetStringAsync($"/api/emission-reports/{id}/findings")).RootElement.GetProperty("findings");
        Assert.Equal("Closed", list[0].GetProperty("status").GetString());
        Assert.False(string.IsNullOrEmpty(list[0].GetProperty("editedBy").GetString()));
        var idare = await LoginAsync("idare");
        Assert.Equal(HttpStatusCode.NotFound, (await idare.GetAsync($"/api/emission-reports/{id}/findings")).StatusCode);
        (await sirket.DeleteAsync($"/api/emission-reports/{id}")).EnsureSuccessStatusCode();
    }

    /// <summary>THETIS V10: doğrulayıcı VR belge sürümü üretir; Satisfactory + DoC issue date → DoC (dönem+2 30 Haziran'a kadar geçerli).</summary>
    [Fact]
    public async Task Verifier_generates_verification_report_and_document_of_compliance()
    {
        var sirket = await LoginAsync("sirket");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2022 });
        var id = (await create.Content.ReadFromJsonAsync<ReportDto>(J))!.Id;
        var dogrulayici = await LoginAsync("dogrulayici");
        var J2 = (string s) => System.Text.Json.JsonDocument.Parse(s).RootElement;

        // taslakken VR = Pending ER Assessment; DoC alanı yok sayılır
        var info = J2(await dogrulayici.GetStringAsync($"/api/emission-reports/{id}/verification-reports"));
        Assert.True(info.GetProperty("canEdit").GetBoolean());
        Assert.Equal("PendingErAssessment", info.GetProperty("vrStatus").GetString());
        Assert.Equal("2024-06-30", info.GetProperty("docExpiryDate").GetString());

        await Tr(sirket, id, "Gonder");
        await Tr(dogrulayici, id, "Dogrula");
        var today = TurkeyTime.Today.ToString("yyyy-MM-dd");
        // DoC issue date zorunlu (Satisfactory)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/verification-reports",
            new { mpNotInThetis = true, vrDate = today })).StatusCode);
        var gen = await dogrulayici.PostAsJsonAsync($"/api/emission-reports/{id}/verification-reports", new
        {
            mpNotInThetis = true, vrDate = today, vrSignatory = "Doğrulayıcı Yöneticisi", docIssueDate = today,
            verificationStatement = "The emission report is free from material misstatements.", observations = "Observations not printed on the pdf files",
        });
        gen.EnsureSuccessStatusCode();
        var vr = J2(await gen.Content.ReadAsStringAsync());
        Assert.Equal(1, vr.GetProperty("version").GetInt32());
        Assert.Equal("Satisfactory", vr.GetProperty("status").GetString());
        Assert.Equal("2024-06-30", vr.GetProperty("docExpiryDate").GetString());
        Assert.Equal("Expired", vr.GetProperty("docStatus").GetString());   // 2022 dönemi: geçerlilik geçmiş

        // şirket görür, üretemez; listede VR durumu
        Assert.Equal(1, J2(await sirket.GetStringAsync($"/api/emission-reports/{id}/verification-reports")).GetProperty("versions").GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await sirket.PostAsJsonAsync($"/api/emission-reports/{id}/verification-reports",
            new { mpNotInThetis = true, vrDate = today, docIssueDate = today })).StatusCode);
        var row = J2(await sirket.GetStringAsync("/api/emission-reports")).GetProperty("reports").EnumerateArray()
            .First(r => r.GetProperty("id").GetString() == id.ToString());
        Assert.Equal("Satisfactory", row.GetProperty("vrStatus").GetString());

        (await dogrulayici.DeleteAsync($"/api/emission-reports/{id}/verification-reports/{vr.GetProperty("id").GetString()}")).EnsureSuccessStatusCode();
    }

    /// <summary>THETIS C18: verifier doğrudan değerlendirir; şirket Submitted to Commission'dan revize eder (Under Revision) ve silebilir.</summary>
    [Fact]
    public async Task Company_revises_submitted_report_to_under_revision_and_deletes_it()
    {
        var sirket = await LoginAsync("sirket");
        var dogrulayici = await LoginAsync("dogrulayici");
        var create = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9126742", regime = "Mrv", period = 2024 });
        var id = (await create.Content.ReadFromJsonAsync<ReportDto>(J))!.Id;

        await Tr(sirket, id, "Gonder");
        Assert.Equal("Dogrulandi", (await (await Tr(dogrulayici, id, "Dogrula")).Content.ReadFromJsonAsync<ReportDto>(J))!.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await sirket.DeleteAsync($"/api/emission-reports/{id}")).StatusCode);
        await Tr(sirket, id, "IdareyeSun");
        var revised = await (await Tr(sirket, id, "YenidenDuzenle")).Content.ReadFromJsonAsync<ReportDto>(J);
        Assert.Equal("DuzeltmeIstendi", revised!.Status);
        Assert.True(revised.Editable);
        Assert.Contains("Gonder", revised.AvailableTriggers);

        Assert.Equal(HttpStatusCode.NoContent, (await sirket.DeleteAsync($"/api/emission-reports/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await sirket.GetAsync($"/api/emission-reports/{id}")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_report_for_same_ship_regime_period_is_rejected()
    {
        var sirket = await LoginAsync("sirket");
        var a = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9127459", regime = "Mrv", period = 2026 });
        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        var b = await sirket.PostAsJsonAsync("/api/emission-reports", new { imo = "9127459", regime = "Mrv", period = 2026 });
        Assert.Equal(HttpStatusCode.Conflict, b.StatusCode);
        // sabit hata kodu ve mevcut raporun kimliği
        var body = System.Text.Json.JsonDocument.Parse(await b.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("duplicate_report", body.GetProperty("code").GetString());
        Assert.Equal(System.Text.Json.JsonDocument.Parse(await a.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetString(),
            body.GetProperty("reportId").GetString());
    }
}
