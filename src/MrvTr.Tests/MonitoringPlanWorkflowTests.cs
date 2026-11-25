using MrvTr.Domain;
using MrvTr.Domain.Monitoring;
using static MrvTr.Domain.Monitoring.MonitoringPlanStatus;

namespace MrvTr.Tests;

/// <summary>
/// İzleme Planı durum makinesi (rapor Tablo 26). Yetkili geçiş kümesi ve "her tetikleyici tek
/// kurum türü" kuralı — controller'dan bağımsız, saf domain birimi.
/// </summary>
public class MonitoringPlanWorkflowTests
{
    [Theory]
    [InlineData(Taslak, MpTrigger.DogrulayiciyaGonder, Dogrulayicida)]
    [InlineData(Revizyonda, MpTrigger.DogrulayiciyaGonder, Dogrulayicida)]
    [InlineData(Dogrulayicida, MpTrigger.Degerlendir, Degerlendirildi)]
    [InlineData(Dogrulayicida, MpTrigger.RevizyonIste, Revizyonda)]
    [InlineData(Degerlendirildi, MpTrigger.RevizyonaAl, Revizyonda)]
    [InlineData(Degerlendirildi, MpTrigger.IdareyeSun, IdareyeSunuldu)]
    public void Allowed_transitions_go_to_expected_state(MonitoringPlanStatus from, MpTrigger t, MonitoringPlanStatus expected)
    {
        Assert.True(MonitoringPlanWorkflow.TryNext(from, t, out var to));
        Assert.Equal(expected, to);
    }

    [Theory]
    [InlineData(Taslak, MpTrigger.Degerlendir)]            // taslak değerlendirilemez
    [InlineData(Taslak, MpTrigger.IdareyeSun)]             // taslak doğrudan idareye sunulamaz
    [InlineData(Dogrulayicida, MpTrigger.IdareyeSun)]      // değerlendirilmeden idareye sunulamaz
    [InlineData(Degerlendirildi, MpTrigger.Degerlendir)]  // iki kez değerlendirilemez
    [InlineData(IdareyeSunuldu, MpTrigger.RevizyonaAl)]    // son durum
    [InlineData(GuncelligiYitirdi, MpTrigger.DogrulayiciyaGonder)] // üstü örtülmüş plan ilerleyemez
    public void Disallowed_transitions_are_rejected(MonitoringPlanStatus from, MpTrigger t)
    {
        Assert.False(MonitoringPlanWorkflow.TryNext(from, t, out _));
    }

    [Theory]
    [InlineData(MpTrigger.Degerlendir, OrganizationType.Dogrulayici)]
    [InlineData(MpTrigger.RevizyonIste, OrganizationType.Dogrulayici)]
    [InlineData(MpTrigger.DogrulayiciyaGonder, OrganizationType.Sirket)]
    [InlineData(MpTrigger.RevizyonaAl, OrganizationType.Sirket)]
    [InlineData(MpTrigger.IdareyeSun, OrganizationType.Sirket)]
    public void Each_trigger_belongs_to_one_actor_type(MpTrigger t, OrganizationType expected)
    {
        Assert.Equal(expected, MonitoringPlanWorkflow.ActorFor(t));
    }

    [Fact]
    public void Terminal_states_have_no_outgoing_triggers()
    {
        Assert.Empty(MonitoringPlanWorkflow.TriggersFrom(IdareyeSunuldu));
        Assert.Empty(MonitoringPlanWorkflow.TriggersFrom(GuncelligiYitirdi));
        Assert.True(MonitoringPlanWorkflow.IsTerminal(IdareyeSunuldu));
        Assert.True(MonitoringPlanWorkflow.IsTerminal(GuncelligiYitirdi));
    }
}
