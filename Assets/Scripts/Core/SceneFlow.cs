using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Oncologie.Core
{
    /// <summary>
    /// Wisselt tussen de IRL-keukenscène en de darmscène (scene loads i.p.v. teleporteren).
    /// De keuze van de speler wordt in een statische sessie bewaard zodat ze een scene-load overleeft.
    ///
    /// De darmscène zelf hoeft niets te weten van dit script: bij het laden van de darmscène
    /// wordt ColonPathRider.onReachedEnd automatisch gekoppeld aan "terug naar IRL".
    /// Zo hoeft niemand de darmscène aan te passen om de flow te laten werken.
    /// </summary>
    public static class SceneFlow
    {
        // Moeten overeenkomen met de scènenamen in Build Settings.
        public const string IrlScene = "IRL_Kitchen";
        public const string DefaultColonScene = "Colon_Cellmoment_Walk";

        /// <summary>Darmscène die geladen wordt. Instelbaar via ExperienceFlowManager (Inspector: "Colon Scene").</summary>
        public static string ColonScene { get; set; } = DefaultColonScene;

        /// <summary>De abstracte zwarte kamer "De Draad" (proloog vóór de keuken, finale na de darm).</summary>
        public const string TimelineScene = "Timeline_DeDraad";
        public enum TimelinePart { None, Prologue, Finale, Rewind }

        /// <summary>
        /// Tweede kans: na het (altijd) slechte eerste einde en de zwarte kamer kom je terug op het moment van de envelop.
        /// Dan kan je Luc wél overtuigen. Wordt gereset door ResetSession (volledig opnieuw beginnen).
        /// </summary>
        public static bool SecondChance { get; private set; }
        /// <summary>Oud: na de darm de finale in de zwarte kamer. Staat uit; de zwarte kamer blijft bereikbaar via het testmenu.</summary>
        public static bool TimelineAfterColon = false;

        /// <summary>"De keuken door de jaren": de tijdsprong tussen de darm en de outro.</summary>
        public const string YearsScene = "Keuken_Tijdsprong";
        /// <summary>Na de darm eerst de keuken door de jaren, dan pas de outro.</summary>
        public static bool YearsAfterColon = true;

        /// <summary>De ziekenhuiskamer: Luc in het bed, de dokter spreekt. Komt meteen na de darm (het eerste, slechte verloop).</summary>
        public const string HospitalScene = "Ziekenhuis";
        /// <summary>Na de darm eerst het ziekenhuis (indien in Build Settings), daarna verder met de jaren/outro.</summary>
        public static bool HospitalAfterColon = true;

        /// <summary>
        /// Het nawoord in de keuken, na het ziekenhuis:
        /// Alone = Luc is er niet meer, de verteller vraagt "wat als hij de test had gedaan?" (daarna de wat-als-jaren);
        /// AfterWhatIf = terug in de lege keuken na de wat-als-jaren, met de klok om de tijd terug te draaien.
        /// </summary>
        public enum Epilogue { None, Alone, AfterWhatIf }
        private static Epilogue _epilogue;
        /// <summary>De goede jaren spelen als "wat als" (niet echt gebeurd). Eenmalig uitlezen door de tijdsprong.</summary>
        private static bool _whatIf;
        /// <summary>De speler zag de wat-als-jaren al: na de tweede kans meteen naar het goede einde (niet nog eens de jaren).</summary>
        public static bool WhatIfSeen { get; private set; }
        private static TimelinePart _timelineRequest;

        /// <summary>Keuze van de speler in de keuken, blijft bewaard over scene-loads heen.</summary>
        public static ScreeningChoice PlayerChoice { get; private set; } = ScreeningChoice.None;

        /// <summary>True wanneer de IRL-scène geladen wordt na de darmrit (dan start de outro i.p.v. de intro).</summary>
        public static bool ReturningFromColon { get; private set; }

        private static bool _loading;
        private static bool _enteredFromIrl;

        public static void LoadColon(ScreeningChoice choice, string sceneName = null)
        {
            if (!string.IsNullOrEmpty(sceneName)) ColonScene = sceneName;
            PlayerChoice = choice;
            ReturningFromColon = false;
            _enteredFromIrl = true;
            Load(ColonScene);
        }

        public static void LoadTimeline(TimelinePart part, ScreeningChoice choice)
        {
            _timelineRequest = part;
            if (choice != ScreeningChoice.None) PlayerChoice = choice;
            Load(TimelineScene);
        }

        /// <summary>Welk deel de zwarte kamer moet spelen (eenmalig uitlezen). None = scène los gestart.</summary>
        public static TimelinePart ConsumeTimelineRequest()
        {
            var p = _timelineRequest;
            _timelineRequest = TimelinePart.None;
            return p;
        }

        /// <summary>Laadt "de keuken door de jaren" voor een keuze (ook gebruikt door het testmenu).</summary>
        public static void LoadYears(ScreeningChoice choice)
        {
            if (choice != ScreeningChoice.None) PlayerChoice = choice;
            Load(YearsScene);
        }

        /// <summary>Einde van de darmrit: de keuken door de jaren (indien in Build Settings), anders meteen de outro.</summary>
        private static void ColonFinished()
        {
            // Eerst de slotzin van de darm laten uitspreken (die start net ná dit event), dan zacht naar zwart.
            var runner = new GameObject("[SceneFlow] einde darm").AddComponent<SceneFlowRunner>();
            runner.StartCoroutine(FinishColon());
        }

        private static IEnumerator FinishColon()
        {
            yield return new WaitForSeconds(0.6f);
            var dm = Oncologie.Dialogue.DialogueManager.Instance;
            float t = 0f;
            while (dm != null && dm.IsPlaying && t < 25f) { t += Time.deltaTime; yield return null; }
            yield return Oncologie.IRL.ScreenFader.Instance.Fade(1f, 1.5f, Color.black);

            if (HospitalAfterColon && Application.CanStreamedLevelBeLoaded(HospitalScene))
            {
                LoadHospital(); // geen "terug in de keuken"-overgang: je komt meteen in het ziekenhuis terecht
            }
            else if (YearsAfterColon && Application.CanStreamedLevelBeLoaded(YearsScene))
            {
                Oncologie.IRL.ColonExitTransition.RequestNext(); // "uit de darm"-overgang in de keuken (los te schakelen)
                LoadYears(PlayerChoice);
            }
            else if (TimelineAfterColon && Application.CanStreamedLevelBeLoaded(TimelineScene)) LoadTimeline(TimelinePart.Finale, PlayerChoice);
            else ReturnToIrl();
        }

        /// <summary>Laadt de ziekenhuiskamer (na de darm, of via het testmenu: H). Altijd het slechte verloop.</summary>
        public static void LoadHospital()
        {
            PlayerChoice = ScreeningChoice.IgnoredTrash;
            Load(HospitalScene);
        }

        /// <summary>
        /// Einde van het ziekenhuis: de lege keuken → "wat als" (de goede jaren) → terug in de lege keuken met de klok
        /// → zwarte kamer → tweede kans → het goede einde.
        /// </summary>
        public static void HospitalFinished() => LoadAlone();

        /// <summary>De lege keuken na het ziekenhuis (Luc is er niet meer), die naar de wat-als-jaren leidt.</summary>
        public static void LoadAlone()
        {
            PlayerChoice = ScreeningChoice.IgnoredTrash;
            ReturningFromColon = false;
            _epilogue = Epilogue.Alone;
            Load(IrlScene);
        }

        /// <summary>De goede jaren als "wat als hij de test had gedaan?" (in de tijdsprong-scène).</summary>
        public static void LoadWhatIf()
        {
            if (!Application.CanStreamedLevelBeLoaded(YearsScene)) { ReturnAloneAfterWhatIf(); return; }
            _whatIf = true;
            LoadYears(ScreeningChoice.InsistedKeys);
        }

        /// <summary>Einde van de wat-als-jaren: terug naar de lege keuken, nu met de klok om opnieuw te kiezen.</summary>
        public static void ReturnAloneAfterWhatIf()
        {
            WhatIfSeen = true;
            PlayerChoice = ScreeningChoice.IgnoredTrash;
            ReturningFromColon = false;
            _epilogue = Epilogue.AfterWhatIf;
            Load(IrlScene);
        }

        /// <summary>Welk nawoord de keuken moet spelen (eenmalig uitlezen).</summary>
        public static Epilogue ConsumeEpilogue()
        {
            var e = _epilogue;
            _epilogue = Epilogue.None;
            return e;
        }

        /// <summary>Spelen de goede jaren als "wat als"? (eenmalig uitlezen)</summary>
        public static bool ConsumeWhatIf()
        {
            bool w = _whatIf;
            _whatIf = false;
            return w;
        }

        /// <summary>Hulpje om vanuit deze statische klasse een coroutine te draaien.</summary>
        private class SceneFlowRunner : MonoBehaviour { }

        /// <summary>Startscherm met de hoofdstukken (eerste scène in Build Settings).</summary>
        public const string MenuScene = "Start_Menu";

        /// <summary>Terug naar het startmenu (demo-sneltoets). Doet niets als het menu niet in de build staat.</summary>
        public static void LoadMenu()
        {
            if (!Application.CanStreamedLevelBeLoaded(MenuScene)) return;
            Time.timeScale = 1f;
            ResetSession();
            _loading = false;
            Load(MenuScene);
        }

        /// <summary>Vanuit de zwarte kamer terug naar de verjaardag, meteen bij de envelop.</summary>
        public static void StartSecondChance()
        {
            SecondChance = true;
            ReturningFromColon = false;
            PlayerChoice = ScreeningChoice.None;
            Load(IrlScene);
        }

        public static void ReturnToIrl()
        {
            ReturningFromColon = true;
            Load(IrlScene);
        }

        /// <summary>Herlaadt de IRL-scène (bv. na "tijd terugdraaien").</summary>
        public static void ReloadIrl() => Load(IrlScene);

        /// <summary>Test-snelkoppeling: laad meteen het einde voor een bepaalde keuze.</summary>
        public static void LoadOutro(ScreeningChoice choice)
        {
            PlayerChoice = choice;
            ReturnToIrl();
        }

        /// <summary>Volledige reset: volgende IRL-load start terug bij de intro.</summary>
        public static void ResetSession()
        {
            PlayerChoice = ScreeningChoice.None;
            ReturningFromColon = false;
            SecondChance = false;
            WhatIfSeen = false;
            _epilogue = Epilogue.None;
            _whatIf = false;
        }

        /// <summary>Wordt door de IRL-scène aangeroepen zodra de terugkeer verwerkt is.</summary>
        public static void ConsumeReturn() => ReturningFromColon = false;

        private static void Load(string sceneName)
        {
            if (_loading) return;
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"SceneFlow: scène '{sceneName}' staat niet in Build Settings.");
                return;
            }
            _loading = true;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Nodig wanneer Domain Reload uit staat in de Editor.
            PlayerChoice = ScreeningChoice.None;
            ReturningFromColon = false;
            _loading = false;
            _enteredFromIrl = false;
            _timelineRequest = TimelinePart.None;
            SecondChance = false;
            WhatIfSeen = false;
            _epilogue = Epilogue.None;
            _whatIf = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _loading = false;
            // Alleen koppelen als we vanuit de keuken kwamen; wie de darmscène los test, blijft daar.
            if (scene.name != ColonScene || !_enteredFromIrl) return;
            _enteredFromIrl = false;

            var rider = Object.FindAnyObjectByType<ColonPathRider>();
            if (rider == null)
            {
                Debug.LogWarning("SceneFlow: geen ColonPathRider gevonden in de darmscène; terugkeer naar IRL is niet gekoppeld.");
                return;
            }
            rider.onReachedEnd.AddListener(ColonFinished);

            // Zachte aankomst: vanuit zwart infaden, zodat de overgang uit de keuken doorloopt.
            var fader = Oncologie.IRL.ScreenFader.Instance;
            fader.SetImmediate(1f);
            fader.StartCoroutine(fader.Fade(0f, 2.5f));
        }
    }
}
