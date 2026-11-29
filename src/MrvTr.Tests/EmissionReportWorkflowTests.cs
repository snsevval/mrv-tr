using MrvTr.Domain;
using MrvTr.Domain.Reporting;
using static MrvTr.Domain.Reporting.EmissionReportStatus;

namespace MrvTr.Tests;

/// <summary>
/// Emisyon Raporu durum makinesi (rapor Tablo 57, S1–S14). Yetkili geçiş kümesi, aktör eşlemesi,
/// revizyon açan geçişler ve S-kodları — saf domain birimi.
/// </summary>
public class EmissionReportWorkflowTests
{
    [Theory]
    [InlineData(Taslak, ErTrigger.Gonder, Gonderildi)]
    [InlineData(DuzeltmeIstendi, ErTrigger.Gonder, Gonderildi)]
    [InlineData(Gonderildi, ErTrigger.DogrulamayaBasla, Dogrulamada)]
    [InlineData(Dogrulamada, ErTrigger.DuzeltmeIste, DuzeltmeIstendi)]
    [InlineData(Dogrulamada, ErTrigger.OlumsuzSonucla, OlumsuzSonuclandi)]
    [InlineData(Dogrulamada, ErTrigger.Dogrula, Dogrulandi)]
    [InlineData(Gonderildi, ErTrigger.Dogrula, Dogrulandi)]                 // THETIS: verifier assesses
    [InlineData(Gonderildi, ErTrigger.OlumsuzSonucla, OlumsuzSonuclandi)]
    [InlineData(Gonderildi, ErTrigger.DuzeltmeIste, DuzeltmeIstendi)]
    [InlineData(OlumsuzSonuclandi, ErTrigger.YenidenDuzenle, DuzeltmeIstendi)]   // Company revises ER → Under Revision
    [InlineData(Dogrulandi, ErTrigger.YenidenDuzenle, DuzeltmeIstendi)]
    [InlineData(IdareyeSunuldu, ErTrigger.YenidenDuzenle, DuzeltmeIstendi)]
    [InlineData(Dogrulandi, ErTrigger.IdareyeSun, IdareyeSunuldu)]
    [InlineData(IdareyeSunuldu, ErTrigger.EkBilgiIste, IdareyeSunuldu)]
    [InlineData(IdareyeSunuldu, ErTrigger.EkBilgiYanitla, IdareyeSunuldu)]
    [InlineData(IdareyeSunuldu, ErTrigger.KararOncesiDuzeltmeIste, DuzeltmeIstendi)]
    [InlineData(IdareyeSunuldu, ErTrigger.IdariKararVer, IdariKararVerildi)]
    [InlineData(IdariKararVerildi, ErTrigger.KararSonrasiDuzelt, Taslak)]
    public void Allowed_S1_S14_transitions(EmissionReportStatus from, ErTrigger t, EmissionReportStatus expected)
    {
        Assert.True(EmissionReportWorkflow.TryNext(from, t, out var to));
        Assert.Equal(expected, to);
    }

    [Theory]
    [InlineData(Taslak, ErTrigger.Dogrula)]           // taslak doğrulanamaz
    [InlineData(Taslak, ErTrigger.IdareyeSun)]        // taslak idareye sunulamaz
    [InlineData(Gonderildi, ErTrigger.IdareyeSun)]    // doğrulanmadan sunulamaz
    [InlineData(Dogrulamada, ErTrigger.IdareyeSun)]   // doğrulanmadan sunulamaz
    [InlineData(Dogrulandi, ErTrigger.Dogrula)]       // iki kez doğrulanamaz
    [InlineData(IdariKararVerildi, ErTrigger.IdariKararVer)] // iki kez karar verilemez
    public void Disallowed_transitions_rejected(EmissionReportStatus from, ErTrigger t)
        => Assert.False(EmissionReportWorkflow.TryNext(from, t, out _));

    [Theory]
    [InlineData(ErTrigger.DogrulamayaBasla, OrganizationType.Dogrulayici)]
    [InlineData(ErTrigger.DuzeltmeIste, OrganizationType.Dogrulayici)]
    [InlineData(ErTrigger.Dogrula, OrganizationType.Dogrulayici)]
    [InlineData(ErTrigger.Gonder, OrganizationType.Sirket)]
    [InlineData(ErTrigger.YenidenDuzenle, OrganizationType.Sirket)]
    [InlineData(ErTrigger.IdareyeSun, OrganizationType.Sirket)]
    [InlineData(ErTrigger.EkBilgiIste, OrganizationType.YetkiliIdare)]
    [InlineData(ErTrigger.KararOncesiDuzeltmeIste, OrganizationType.YetkiliIdare)]
    [InlineData(ErTrigger.IdariKararVer, OrganizationType.YetkiliIdare)]
    public void Each_trigger_belongs_to_one_actor_type(ErTrigger t, OrganizationType expected)
        => Assert.Equal(expected, EmissionReportWorkflow.ActorFor(t));

    [Theory]
    [InlineData(ErTrigger.DuzeltmeIste, true)]
    [InlineData(ErTrigger.YenidenDuzenle, true)]
    [InlineData(ErTrigger.KararOncesiDuzeltmeIste, true)]
    [InlineData(ErTrigger.KararSonrasiDuzelt, true)]
    [InlineData(ErTrigger.Gonder, false)]
    [InlineData(ErTrigger.Dogrula, false)]
    [InlineData(ErTrigger.IdariKararVer, false)]
    public void Only_correction_transitions_open_a_new_revision(ErTrigger t, bool opens)
        => Assert.Equal(opens, EmissionReportWorkflow.OpensRevision(t));

    [Theory]
    [InlineData(Taslak, ErTrigger.Gonder, "S2")]
    [InlineData(Dogrulamada, ErTrigger.Dogrula, "S6")]
    [InlineData(OlumsuzSonuclandi, ErTrigger.YenidenDuzenle, "S7")]
    [InlineData(Dogrulandi, ErTrigger.YenidenDuzenle, "S8")]
    [InlineData(IdareyeSunuldu, ErTrigger.KararOncesiDuzeltmeIste, "S12")]
    [InlineData(IdariKararVerildi, ErTrigger.KararSonrasiDuzelt, "S14")]
    public void Step_codes_match_report(EmissionReportStatus from, ErTrigger t, string code)
        => Assert.Equal(code, EmissionReportWorkflow.StepCode(from, t));
}
