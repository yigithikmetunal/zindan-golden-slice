using UnityEngine;
using Zindan.Core;

namespace Zindan.UI
{
    /// <summary>
    /// DontDestroyOnLoad session carrier transferring the custom 1-5 hero PartyState
    /// created in PartySetup.unity into GoldenSlice_KulGecesi.unity and all subsequent chapters.
    /// </summary>
    public sealed class CampaignSessionManager : MonoBehaviour
    {
        public static CampaignSessionManager Instance { get; private set; }

        public PartyState ActivePartyState { get; set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static CampaignSessionManager EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("CampaignSessionManager");
            return go.AddComponent<CampaignSessionManager>();
        }

        public void Clear()
        {
            ActivePartyState = null;
        }
    }
}
