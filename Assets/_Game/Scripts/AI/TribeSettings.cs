using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>Tuning of the people you meet and live with (#70, #81). Loaded from Resources/TribeSettings.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Tribe Settings", fileName = "TribeSettings")]
    public class TribeSettings : ScriptableObject
    {
        [Header("Meeting people")]
        [Tooltip("Most people in the world at once, the one you have not helped yet included.")]
        public int maxPeople = 8;
        [Tooltip("Game hours before the first person can turn up.")]
        public float firstMeetingHours = 20f;
        [Tooltip("Game hours between one person and the next.")]
        public Vector2 meetingHours = new Vector2(48f, 96f);
        [Tooltip("Sharp senses (Perception) find people this much more often (0.5 = half again).")]
        public float perceptionMeetingBonus = 0.5f;
        public Vector2 meetingDistance = new Vector2(45f, 80f);
        [Tooltip("Game hours a person in need waits for help before moving on.")]
        public float waitsForHelpHours = 24f;
        [Tooltip("Real seconds between calls for help, and how far they carry (m).")]
        public float callSeconds = 25f;
        public float callRange = 110f;
        [Tooltip("Sharp senses hear the call this much farther.")]
        public float perceptionCallBonus = 0.3f;
        [Range(0f, 1f)] public float hurtChance = 0.5f;
        [Range(0f, 100f)] public float hurtHealth = 40f;
        [Tooltip("How full (0-100) a hungry stranger must be to come with you, and how much less for someone who reads people well (Perception).")]
        public float fedToJoin = 50f;
        public float perceptionJoinBonus = 15f;

        [Header("Needs")]
        public float maxHealth = 100f;
        [Tooltip("Fullness lost each game hour (times the kind of person's hunger).")]
        public float hungerPerHour = 2f;
        [Tooltip("Fullness for each hunger point of a food.")]
        public float foodFactor = 1.5f;
        public float eatsBelow = 60f;
        public float hungryBelow = 30f;
        [Tooltip("Left alone far from you they find food for themselves: never emptier than this.")]
        public float ownForagingFed = 25f;
        public float healPerHour = 3f;
        [Tooltip("Air (C) at which they freeze, and how much lower it is for a body that loses no heat at all.")]
        public float coldBelowC = -8f;
        public float coldBodyC = 20f;
        [Tooltip("Game hours of starving or freezing after which they leave you.")]
        public float leaveAfterHours = 36f;
        [Tooltip("Game hours between complaints.")]
        public float complainHours = 4f;

        [Header("Moving")]
        public float walkSpeed = 1.5f;
        public float runSpeed = 5f;
        public float followDistance = 3.5f;
        public float catchUpDistance = 45f;
        [Tooltip("Living somewhere: how far from that spot they walk around, and for how long they stand (s).")]
        public float homeRadius = 10f;
        public Vector2 idleSeconds = new Vector2(8f, 25f);
        public float fireRange = 20f;
        [Tooltip("They take food out of a basket this close (m).")]
        public float basketRange = 12f;
        [Tooltip("Farther than this from you they are put away; closer than the second they are back.")]
        public float storeDistance = 100f, wakeDistance = 85f;

        [Header("Danger")]
        public float threatRange = 12f;
        public float hitReach = 2.2f;
        public float hitDamage = 9f;
        public float hitSeconds = 1.4f;
        [Tooltip("A person good at hunting hits this much harder.")]
        public float hunterDamage = 1.7f;
        [Range(0f, 1f)] public float fleeHealth = 0.35f;
        [Tooltip("Real seconds a body lies before it is gone.")]
        public float bodySeconds = 600f;

        [Header("Names")]
        public string[] maleNames = { "Aru", "Tomak", "Beru", "Oden", "Karu", "Dagan", "Rohu", "Hakan", "Uldo", "Tarek", "Moru", "Yaro" };
        public string[] femaleNames = { "Una", "Sela", "Mira", "Ayla", "Nari", "Isha", "Tuva", "Leha", "Runa", "Orna", "Keva", "Dima" };

        private static TribeSettings instance;
        public static TribeSettings Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<TribeSettings>("TribeSettings");
                return instance != null ? instance : instance = CreateInstance<TribeSettings>();
            }
        }
    }
}
