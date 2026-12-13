using DuskCore.Loading;
using UnityEngine;

namespace DuskPresentation.Menus
{
    /// <summary>Connects the original Dusk Next front end to offline, host and LAN flows.</summary>
    public sealed class DuskNextConnectPanel : MonoBehaviour
    {
        public DuskInfrastructure.Runtime.DuskNextRuntime runtime;
        public string address = "127.0.0.1";
        public DuskNextTitleScreen titleScreen;

        public bool MenuSessionActive => runtime != null && runtime.HasLocalPlayer;
        public string MenuServerAddress => string.IsNullOrWhiteSpace(address) ? "127.0.0.1" : address.Trim();

        private void Awake()
        {
            runtime ??= FindAnyObjectByType<DuskInfrastructure.Runtime.DuskNextRuntime>();
            titleScreen ??= GetComponentInChildren<DuskNextTitleScreen>(true);
            if (titleScreen == null) titleScreen = gameObject.AddComponent<DuskNextTitleScreen>();
            titleScreen.CommandRequested += HandleCommand;
            if (runtime != null)
            {
                runtime.LoadingChanged += HandleLoadingChanged;
                runtime.LoadingFinished += HandleLoadingFinished;
                runtime.LoadingFailed += HandleLoadingFailed;
            }
        }

        private void Start()
        {
            if (titleScreen != null) titleScreen.Show();
        }

        private void OnDestroy()
        {
            if (titleScreen != null) titleScreen.CommandRequested -= HandleCommand;
            if (runtime != null)
            {
                runtime.LoadingChanged -= HandleLoadingChanged;
                runtime.LoadingFinished -= HandleLoadingFinished;
                runtime.LoadingFailed -= HandleLoadingFailed;
            }
        }

        private void HandleLoadingChanged(DuskLoadingProgress progress)
        {
            if (titleScreen != null) titleScreen.SetLoadingProgress(progress.Percent, progress.Phase);
        }

        // The screen lifts only once the runtime reports the player ready.
        // During the menu backdrop load the world streams behind the menu and
        // the screen must stay up (the runtime owns that transition).
        private void HandleLoadingFinished()
        {
            if (titleScreen == null) return;
            if (runtime != null && runtime.MenuBackdropActive) return;
            titleScreen.SetLoadingProgress(100, "Hazır");
            titleScreen.Hide();
        }

        private void HandleLoadingFailed(string message)
        {
            if (titleScreen == null) return;
            titleScreen.Show();
            titleScreen.SetStatus(message);
        }

        private void HandleCommand(DuskNextMainMenuCommand command)
        {
            switch (command)
            {
                case DuskNextMainMenuCommand.PlayOffline: PlayOffline(); break;
                case DuskNextMainMenuCommand.StartHost: StartHost(); break;
                case DuskNextMainMenuCommand.Connect: Connect(titleScreen.ServerAddress); break;
                case DuskNextMainMenuCommand.Quit: Application.Quit(); break;
            }
        }

        /// <summary>
        /// Shows the loading screen for a world load. A null load means the session
        /// could not be started; the menu comes back with the reason.
        /// </summary>
        private bool ShowLoading(Coroutine load, string message, string failure)
        {
            if (load == null)
            {
                titleScreen?.Show();
                titleScreen?.SetStatus(failure);
                return false;
            }
            titleScreen?.BeginLoading(message);
            return true;
        }

        public void PlayOffline()
        {
            if (runtime == null) { titleScreen?.SetStatus("Runtime bulunamadı."); return; }
            runtime.autoStartHost = false;
            SavePlayerName();
            ShowLoading(runtime.BeginOfflineLoad(), "Dünya hazırlanıyor", "Çevrimdışı oyun başlatılamadı.");
        }

        public void StartHost()
        {
            if (runtime == null) { titleScreen?.SetStatus("Runtime bulunamadı."); return; }
            runtime.serverAddress = MenuServerAddress;
            runtime.autoStartHost = false;
            SavePlayerName();
            if (!runtime.StartHost())
            {
                titleScreen?.Show();
                titleScreen?.SetStatus("Sunucu başlatılamadı. Port kullanımda olabilir.");
                return;
            }
            ShowLoading(runtime.BeginWorldLoad(), "Oyuncu bekleniyor", "Sunucu başlatılamadı. Port kullanımda olabilir.");
        }

        public void Connect(string serverAddress)
        {
            if (runtime == null) { titleScreen?.SetStatus("Runtime bulunamadı."); return; }
            address = string.IsNullOrWhiteSpace(serverAddress) ? "127.0.0.1" : serverAddress.Trim();
            runtime.serverAddress = address;
            SavePlayerName();
            if (!runtime.StartClient())
            {
                titleScreen?.Show();
                titleScreen?.SetStatus("Sunucuya bağlanılamadı. Adresi kontrol edin.");
                return;
            }
            ShowLoading(runtime.BeginWorldLoad(), "Oyuncu bekleniyor", "Sunucuya bağlanılamadı. Adresi kontrol edin.");
        }

        private void SavePlayerName()
        {
            string playerName = titleScreen != null ? titleScreen.PlayerName : DuskNextMainMenuPreferences.LoadPlayerName();
            if (string.IsNullOrWhiteSpace(playerName)) playerName = "Oyuncu";
            DuskNextMainMenuPreferences.StorePlayerName(playerName);
            if (titleScreen != null) titleScreen.SetPlayerName(playerName);
        }
    }
}


