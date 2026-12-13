using Debug = UnityEngine.Debug;
using DuskPresentation.Menus;
using NUnit.Framework;
using UnityEngine;

namespace DuskEditor.Debug
{
    public sealed class DuskNextMainMenuTests
    {
        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey(DuskNextMainMenuPreferences.SensitivityKey);
            PlayerPrefs.DeleteKey(DuskNextMainMenuPreferences.FieldOfViewKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void TitleScreen_RequestsExpectedCommands()
        {
            var host = new GameObject("Dusk Next Front Menu Test");
            try
            {
                DuskNextTitleScreen menu = host.AddComponent<DuskNextTitleScreen>();
                DuskNextMainMenuCommand? requested = null;
                menu.CommandRequested += command => requested = command;

                menu.RequestPlayOffline();
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.PlayOffline));

                menu.RequestStartHost();
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.StartHost));

                menu.RequestConnect();
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.Connect));

                menu.RequestQuit();
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.Quit));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TitleScreen_ActualButtonsDispatchExpectedCommands()
        {
            var host = new GameObject("Dusk Next Button Test");
            try
            {
                DuskNextTitleScreen menu = host.AddComponent<DuskNextTitleScreen>();
                menu.Show();
                DuskNextMainMenuCommand? requested = null;
                menu.CommandRequested += command => requested = command;

                Assert.That(InvokeButton("Choice 01"), Is.Not.Null, "Offline button is missing.");
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.PlayOffline));

                Assert.That(InvokeButton("Choice 02"), Is.Not.Null, "Host button is missing.");
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.StartHost));

                Assert.That(InvokeButton("Choice 03"), Is.Not.Null, "Connect button is missing.");
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.Connect));

                Assert.That(InvokeButton("Choice 05"), Is.Not.Null, "Exit button is missing.");
                Assert.That(requested, Is.EqualTo(DuskNextMainMenuCommand.Quit));

                GameObject settings = FindDescendant(host, "Settings");
                Assert.That(settings, Is.Not.Null, "Settings layer is missing.");
                Assert.That(settings.activeSelf, Is.False);
                GameObject backObject = FindDescendant(host, "Choice 06");
                Assert.That(backObject, Is.Not.Null, "Back button is missing.");
                Assert.That(backObject.transform.parent, Is.EqualTo(settings.transform), "Back button must stay inside the settings layer.");
                Assert.That(backObject.activeInHierarchy, Is.False, "Back button must be hidden on the main screen.");
                InvokeButton("Choice 04");
                Assert.That(settings.activeSelf, Is.True, "Settings button did not open the settings layer.");
                UnityEngine.UI.Button back = backObject.GetComponent<UnityEngine.UI.Button>();
                Assert.That(back, Is.Not.Null, "Back button has no Button component.");
                back.onClick.Invoke();
                Assert.That(settings.activeSelf, Is.False, "Back button did not close the settings layer.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TitleScreen_MainChoicesDoNotOverlap()
        {
            var host = new GameObject("Dusk Next Choice Layout Test");
            try
            {
                DuskNextTitleScreen menu = host.AddComponent<DuskNextTitleScreen>();
                menu.Show();

                string[] names = { "Choice 01", "Choice 02", "Choice 03", "Choice 04", "Choice 05" };
                for (int i = 0; i < names.Length; i++)
                {
                    GameObject choice = FindDescendant(host, names[i]);
                    Assert.That(choice, Is.Not.Null, names[i] + " is missing.");
                    RectTransform rect = choice.GetComponent<RectTransform>();
                    Assert.That(rect.anchorMin.y, Is.EqualTo(rect.anchorMax.y),
                        names[i] + " must use a fixed vertical anchor.");
                    Assert.That(rect.offsetMax.y - rect.offsetMin.y, Is.EqualTo(30f).Within(.01f),
                        names[i] + " must occupy one 30-pixel row.");
                    if (i > 0)
                    {
                        RectTransform previous = FindDescendant(host, names[i - 1]).GetComponent<RectTransform>();
                        Assert.That(previous.offsetMin.y, Is.GreaterThan(rect.offsetMax.y),
                            names[i] + " overlaps the previous choice and may intercept its click.");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TitleScreen_HidesAndReveals()
        {
            var host = new GameObject("Dusk Next Title Screen Test");
            try
            {
                DuskNextTitleScreen menu = host.AddComponent<DuskNextTitleScreen>();
                menu.Show();
                Assert.That(menu.IsVisible, Is.True);
                menu.Hide();
                Assert.That(menu.IsVisible, Is.False);
                menu.Show();
                Assert.That(menu.IsVisible, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void TitleScreen_LoadingShowsProgressAndClosesWithHide()
        {
            var host = new GameObject("Dusk Next Loading Test");
            try
            {
                DuskNextTitleScreen menu = host.AddComponent<DuskNextTitleScreen>();
                menu.BeginLoading("Dünya hazırlanıyor");
                Assert.That(menu.IsVisible, Is.True);
                Assert.That(menu.LoadingPercent, Is.EqualTo(0));
                Transform loadingLayer = menu.transform.Find("Dusk Next Title Screen/Loading");
                Assert.That(loadingLayer, Is.Not.Null);
                Assert.That(loadingLayer.gameObject.activeSelf, Is.True, "The loading layer must cover the menu while world chunks are prepared.");

                menu.SetLoadingProgress(100, "Hazır");
                Assert.That(menu.LoadingPercent, Is.EqualTo(100));
                menu.SetLoadingProgress(140, "Hazır");
                Assert.That(menu.LoadingPercent, Is.EqualTo(100), "The percentage is clamped.");
                menu.SetLoadingProgress(-5, null);
                Assert.That(menu.LoadingPercent, Is.EqualTo(0));

                menu.Hide();
                Assert.That(menu.IsLoading, Is.False);
                Assert.That(menu.IsVisible, Is.False);
                menu.Show();
                Assert.That(menu.IsLoading, Is.False, "Returning to the menu must not keep the loading layer.");
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Preferences_ClampAndRoundTripValues()
        {
            DuskNextMainMenuPreferences.SetSensitivity(100f);
            DuskNextMainMenuPreferences.SetFieldOfView(1f);

            Assert.That(DuskNextMainMenuPreferences.LoadSensitivity(), Is.EqualTo(DuskNextMainMenuPreferences.MaxSensitivity));
            Assert.That(DuskNextMainMenuPreferences.LoadFieldOfView(), Is.EqualTo(DuskNextMainMenuPreferences.MinFieldOfView));

            DuskNextMainMenuPreferences.SetSensitivity(3.25f);
            DuskNextMainMenuPreferences.SetFieldOfView(72f);
            Assert.That(DuskNextMainMenuPreferences.LoadSensitivity(), Is.EqualTo(3.25f));
            Assert.That(DuskNextMainMenuPreferences.LoadFieldOfView(), Is.EqualTo(72f));

        }
        private static GameObject FindDescendant(GameObject parent, string objectName)
        {
            Transform[] descendants = parent.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++)
                if (descendants[i].name == objectName) return descendants[i].gameObject;
            return null;
        }

        private static UnityEngine.UI.Button InvokeButton(string objectName)
        {
            GameObject buttonObject = GameObject.Find(objectName);
            if (buttonObject == null) return null;
            UnityEngine.UI.Button button = buttonObject.GetComponent<UnityEngine.UI.Button>();
            if (button == null) return null;
            button.onClick.Invoke();
            return button;
        }
    }
}


