#if UNITY_EDITOR
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using UnityEngine;

namespace DaggerfallWorkshop.PortableRuntimeV2.Tests
{
    /// <summary>
    /// Captures the real MobilePersonNPC randomized attributes without
    /// loading billboard textures or mutating shared material caches.
    /// </summary>
    public sealed class PortableRuntimeV2RandomCaptureMobilePersonAsset : MobilePersonAsset
    {
        public Races LastRace { get; private set; }
        public Genders LastGender { get; private set; }
        public int LastOutfitVariant { get; private set; }
        public bool LastIsGuard { get; private set; }
        public int LastFaceVariant { get; private set; }
        public int LastFaceRecordId { get; private set; }

        public override bool IsIdle { get; set; }

        public override void SetPerson(
            Races race,
            Genders gender,
            int personVariant,
            bool isGuard,
            int personFaceVariant,
            int personFaceRecordId)
        {
            LastRace = race;
            LastGender = gender;
            LastOutfitVariant = personVariant;
            LastIsGuard = isGuard;
            LastFaceVariant = personFaceVariant;
            LastFaceRecordId = personFaceRecordId;
        }

        public override Vector3 GetSize()
        {
            return Vector3.one;
        }
    }
}
#endif
