using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GheGame.Game.UI
{
    /// <summary>
    /// Holds the Boot splash overlay on screen, loads MainMenu asynchronously,
    /// then smoothly fades the overlay out over the live MainMenu scene.
    /// </summary>
    public sealed class BootFadeController : MonoBehaviour
    {
        [Header("Scene References")]
        [Tooltip("Assign the BootOverlay GameObject (or its parent Canvas).")]
        [SerializeField] private GameObject bootOverlay;

        [Tooltip("Assign the CanvasGroup component attached to BootOverlay.")]
        [SerializeField] private CanvasGroup overlayCanvasGroup;

        [Header("Transition Settings")]
        [SerializeField] private string nextSceneName = SceneNames.MainMenu;
        [SerializeField] private float holdDuration = 2.5f;
        [SerializeField] private float fadeOutDuration = 1.5f;

        private Canvas _persistentCanvas;

        private IEnumerator Start()
        {
            if (overlayCanvasGroup == null && bootOverlay != null)
            {
                overlayCanvasGroup = bootOverlay.GetComponent<CanvasGroup>();
            }

            if (overlayCanvasGroup == null)
            {
                GameLog.Warn("[BootFadeController] Missing CanvasGroup on BootOverlay; loading " + nextSceneName + " directly.");
                SceneManager.LoadScene(nextSceneName);
                yield break;
            }

            // Ensure raycasts don't block MainMenu buttons during fade
            overlayCanvasGroup.alpha = 1f;
            overlayCanvasGroup.interactable = false;
            overlayCanvasGroup.blocksRaycasts = false;

            // Keep both this controller and the Boot Canvas alive across SceneManager.LoadSceneAsync
            DontDestroyOnLoad(transform.root.gameObject);

            Canvas parentCanvas = overlayCanvasGroup.GetComponentInParent<Canvas>();
            if (parentCanvas != null)
            {
                _persistentCanvas = parentCanvas.rootCanvas;
                _persistentCanvas.sortingOrder = 999; // Draw on top of MainMenu Canvas while fading
                DontDestroyOnLoad(_persistentCanvas.gameObject);
            }

            if (holdDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDuration);
            }

            if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                GameLog.Error("[BootFadeController] Scene '" + nextSceneName + "' is not added to File > Build Settings!");
                yield break;
            }

            AsyncOperation loadOp = SceneManager.LoadSceneAsync(nextSceneName, LoadSceneMode.Single);
            while (loadOp != null && !loadOp.isDone)
            {
                yield return null;
            }

            // Wait one rendered frame so MainMenu UI is fully drawn underneath before fading
            yield return null;

            float elapsed = 0f;
            float duration = Mathf.Max(0.01f, fadeOutDuration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                overlayCanvasGroup.alpha = Mathf.SmoothStep(1f, 0f, t);
                yield return null;
            }

            overlayCanvasGroup.alpha = 0f;

            if (_persistentCanvas != null && _persistentCanvas.gameObject != transform.root.gameObject)
            {
                Destroy(_persistentCanvas.gameObject);
            }

            Destroy(transform.root.gameObject);
        }
    }
}
