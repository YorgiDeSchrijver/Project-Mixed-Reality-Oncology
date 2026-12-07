using UnityEngine;

namespace Oncologie.IRL
{
    /// <summary>
    /// Laat groepjes extra props (onder Keuken_Extra_Props) meeschakelen met de verhaal-sets van de keuken
    /// (Set_Birthday / Set_Grey / Set_Future), zonder dat de props zelf onder IRL_Kitchen_Set moeten hangen.
    /// Werkt ook in Keuken_Tijdsprong: daar schakelt KitchenTimelapse dezelfde sets aan en uit.
    ///
    ///  - birthdayOnly: zichtbaar zolang het feest er staat (taartschep, gebaksbordjes, slingers...)
    ///  - greyOnly:     zichtbaar in het slechte einde (verwelkte plant, oude fruitschaal)
    ///  - notGrey:      zichtbaar zolang het NIET slecht afloopt (gezonde plant, verse fruitschaal)
    ///  - youngOnly:    zichtbaar zolang de tijd nog niet versprongen is (de jonge hond)
    ///  - oldOnly:      zichtbaar na de tijdsprong, goed (Set_Future) of slecht (Set_Grey) einde (de oude hond)
    /// Ingevuld door het menu "Oncologie → Richt keuken in (extra props)".
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class PropSetFollower : MonoBehaviour
    {
        [Header("Verhaal-sets (uit IRL_Kitchen_Set)")]
        public GameObject setBirthday;
        public GameObject setGrey;
        public GameObject setFuture;

        [Header("Groepjes props")]
        public GameObject birthdayOnly;
        public GameObject greyOnly;
        public GameObject notGrey;
        public GameObject youngOnly;
        public GameObject oldOnly;

        private void LateUpdate()
        {
            bool birthday = setBirthday != null && setBirthday.activeSelf;
            bool grey = setGrey != null && setGrey.activeSelf;
            Set(birthdayOnly, birthday);
            Set(greyOnly, grey);
            Set(notGrey, !grey);
            bool later = grey || (setFuture != null && setFuture.activeSelf);
            Set(youngOnly, !later);
            Set(oldOnly, later);
        }

        private static void Set(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
