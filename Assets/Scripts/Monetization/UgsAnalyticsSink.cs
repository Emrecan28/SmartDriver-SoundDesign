using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Analytics;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.UnityConsent;

/// <summary>
/// MonAnalytics olaylarini Unity Analytics'e (Unity Gaming Services) gonderir.
///  * Sadece oyuncu izin ekraninda analitige izin verdiyse (KVKK / GDPR) ve cocuk degilse veri cihazdan cikar.
///  * Sadece bolum olaylari gider (bolum basla / bitti / kaybetti / yarida birakti); Unity panelinde
///    "Event Manager" altinda ayni adla ve ayni parametrelerle tanimli olmalidir (bkz. Docs/Analytics.md).
///  * Proje Unity hesabina baglanmamissa sessizce devre disi kalir (oyun etkilenmez).
/// </summary>
public sealed class UgsAnalyticsSink : IAnalyticsSink
{
    private static readonly Dictionary<string, string> Events = new Dictionary<string, string>
    {
        { "level_start", "levelStart" },
        { "level_complete", "levelComplete" },
        { "level_fail", "levelFail" },
        { "level_quit", "levelQuit" },
    };

    private static readonly Dictionary<string, string> Params = new Dictionary<string, string>
    {
        { "mode", "mode" }, { "level", "level" }, { "stars", "stars" }, { "coins", "coins" },
        { "reason", "failReason" }, { "consecutive_fails", "consecutiveFails" },
        { "attempt", "attempt" }, { "moves", "moves" }, { "optimalMoves", "optimalMoves" }, { "moveLimit", "moveLimit" },
        { "timeSec", "timeSec" }, { "hints", "hints" }, { "tows", "tows" }, { "extraMoves", "extraMoves" },
        { "extraTime", "extraTime" }, { "crashes", "crashes" },
    };

    private static bool _ready, _starting;
    private static int _consent = -1;   // -1 bilinmiyor, 0 yok, 1 var

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        MonAnalytics.AddSink(new UgsAnalyticsSink());
        if (Allowed()) _ = Init();      // izin yoksa Unity servisleri hic baslatilmaz
    }

    /// <summary>Oyuncu analitige acikca izin verdi mi (ve cocuk degil mi)?</summary>
    private static bool Allowed()
    {
        global::ConsentState s = ConsentManager.Effective();
        return s.answered && s.analytics && !s.childDirected;
    }

    private static async Task Init()
    {
        if (_starting) return;
        _starting = true;
        try
        {
            await UnityServices.InitializeAsync();
            _ready = true;
            SyncConsent();
        }
        catch (System.Exception e)
        {
            string inner = "";
            for (System.Exception x = e.InnerException; x != null; x = x.InnerException) inner += " | " + x.GetType().Name + ": " + x.Message;
            if (e is System.AggregateException ag)
                foreach (System.Exception x in ag.InnerExceptions) inner += " | " + x.GetType().Name + ": " + x.Message;
            Debug.LogWarning("[Analytics] Unity Services baslatilamadi: " + e.Message + inner);
        }
    }

    private static void SyncConsent()
    {
        int allow = Allowed() ? 1 : 0;
        if (allow == _consent) return;
        _consent = allow;
        UnityEngine.UnityConsent.ConsentState cs = EndUserConsent.GetConsentState();
        cs.AnalyticsIntent = allow == 1 ? ConsentStatus.Granted : ConsentStatus.Denied;
        EndUserConsent.SetConsentState(cs);
    }

    public void Log(string eventName, IReadOnlyDictionary<string, object> parameters)
    {
        if (!_starting && Allowed()) _ = Init();      // izin sonradan verildiyse simdi baslar
        if (!_ready || !Events.TryGetValue(eventName, out string name)) return;
        try
        {
            SyncConsent();
            if (_consent != 1) return;
            CustomEvent e = new CustomEvent(name);
            foreach (KeyValuePair<string, object> kv in parameters)
            {
                if (!Params.TryGetValue(kv.Key, out string key) || kv.Value == null) continue;
                switch (kv.Value)
                {
                    case int i: e.Add(key, i); break;
                    case float f: e.Add(key, f); break;
                    case double d: e.Add(key, (float)d); break;
                    default: e.Add(key, kv.Value.ToString()); break;
                }
            }
            AnalyticsService.Instance.RecordEvent(e);
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Analytics] olay gonderilemedi: " + ex.Message);
        }
    }
}
