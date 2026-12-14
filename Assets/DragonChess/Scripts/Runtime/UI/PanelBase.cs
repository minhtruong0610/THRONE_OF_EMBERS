using System.Collections;
using UnityEngine;

namespace DragonChess.Runtime
{
    /// <summary>Shared fade + pop-in behaviour for the modal panels (GameOver, EnemyInfo): alpha fade, panelRoot scales 0.85 -> 1 (backOut).</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class PanelBase : MonoBehaviour
    {
        [SerializeField] protected RectTransform panelRoot;

        private CanvasGroup group;
        private Coroutine anim;

        protected CanvasGroup Group => group != null ? group : (group = GetComponent<CanvasGroup>());

        protected void FadeIn(float fadeSeconds, float popSeconds)
        {
            gameObject.SetActive(true);
            Group.alpha = 0f;
            Group.blocksRaycasts = true;
            Group.interactable = true;
            if (panelRoot != null) panelRoot.localScale = new Vector3(0.85f, 0.85f, 1f);
            Restart(FadeInRoutine(fadeSeconds, popSeconds));
        }

        private IEnumerator FadeInRoutine(float fadeSeconds, float popSeconds)
        {
            if (panelRoot != null) StartCoroutine(Tween.Scale(panelRoot, 1f, popSeconds, Ease.BackOut));
            yield return Tween.Alpha(Group, 1f, fadeSeconds, Ease.Linear);
        }

        protected void FadeOut(bool instant, float fadeSeconds)
        {
            if (instant || !gameObject.activeInHierarchy)
            {
                if (anim != null) StopCoroutine(anim);
                anim = null;
                Group.alpha = 0f;
                gameObject.SetActive(false);
                return;
            }
            Group.interactable = false;
            Restart(FadeOutRoutine(fadeSeconds));
        }

        private IEnumerator FadeOutRoutine(float fadeSeconds)
        {
            yield return Tween.Alpha(Group, 0f, fadeSeconds, Ease.Linear);
            gameObject.SetActive(false);
        }

        private void Restart(IEnumerator routine)
        {
            if (anim != null) StopCoroutine(anim);
            anim = StartCoroutine(routine);
        }
    }
}
