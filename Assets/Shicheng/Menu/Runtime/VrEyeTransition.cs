using System;
using System.Collections;
using System.Collections.Generic;
using FarmSide.Finale;
using UnityEngine;

namespace FarmSide.Menu
{
    [RequireComponent(typeof(ScreenFader))]
    public sealed class VrEyeTransition : MonoBehaviour
    {
        static VrEyeTransition active;

        [SerializeField] ScreenFader fader;
        [SerializeField, Min(0f)] float fadeOut = 1.2f, fadeIn = 1.2f;
        [SerializeField, Min(1f)] float closedTimeout = 35f;

        Action<bool> completion;
        readonly Stack<IEnumerator> work = new();
        bool eyesClosed;

        public bool IsRunning => active == this;

        public void Configure(ScreenFader screen, float closeSeconds, float openSeconds, float timeoutSeconds)
        {
            fader = screen;
            fadeOut = closeSeconds;
            fadeIn = openSeconds;
            closedTimeout = timeoutSeconds;
        }

        public bool TryPlay(Func<IEnumerator> whileClosed, Action<bool> completed = null)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || active != null || fader == null ||
                fader.fadeMaterial == null || fader.fadeMaterial.shader == null ||
                !fader.fadeMaterial.shader.isSupported || Camera.main == null || whileClosed == null) return false;

            foreach (var existing in FindObjectsByType<ScreenFader>(FindObjectsSortMode.None))
                if (existing.IsFading || existing.Alpha > 0.001f) return false;

            active = this;
            completion = completed;
            StartCoroutine(Play(whileClosed));
            return true;
        }

        // Call just after enabling a replacement camera, before it submits a frame.
        public bool CoverCurrentCamera()
        {
            if (!IsRunning || !eyesClosed || Camera.main == null) return false;
            fader.FadeOut(Color.black, 0f).MoveNext();
            return fader.Alpha >= 1f;
        }

        IEnumerator Play(Func<IEnumerator> whileClosed)
        {
            // Let the caller lock input before starting the fade, including a zero-second debug fade.
            yield return null;
            yield return fader.FadeOut(Color.black, fadeOut);
            eyesClosed = fader.Alpha >= 1f;
            bool success = eyesClosed && TryBegin(whileClosed, work);
            if (!eyesClosed) Debug.LogError("[Transition] The XR camera was not covered. Closed work was skipped.", this);
            double deadline = Time.realtimeSinceStartupAsDouble + Mathf.Max(1f, closedTimeout);
            AsyncOperation waiting = null;

            while (success && work.Count > 0)
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                {
                    Debug.LogError("[Transition] Closed work timed out. Restoring the view.", this);
                    success = false;
                    break;
                }
                if (waiting == null || waiting.isDone)
                {
                    waiting = null;
                    success = Advance(work, out waiting);
                    if (work.Count == 0) break;
                }
                yield return null;
            }

            DisposeWork();
            eyesClosed = false;
            yield return fader.FadeIn(fadeIn);
            if (fader.Alpha > 0.001f)
                Debug.LogError("[Transition] No tracked camera was available to reveal. The host must restore its XR camera.", this);
            Complete(success && fader.Alpha <= 0.001f);
        }

        bool TryBegin(Func<IEnumerator> begin, Stack<IEnumerator> work)
        {
            try
            {
                var routine = begin();
                if (routine == null) throw new InvalidOperationException("No closed-work routine was supplied.");
                work.Push(routine);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                return false;
            }
        }

        bool Advance(Stack<IEnumerator> work, out AsyncOperation waiting)
        {
            waiting = null;
            try
            {
                // Flatten nested routines so one timeout also covers nested asynchronous work.
                while (work.Count > 0)
                {
                    var step = work.Peek();
                    if (!step.MoveNext())
                    {
                        Dispose(work.Pop());
                        continue;
                    }
                    object yielded = step.Current;
                    if (yielded is IEnumerator nested)
                    {
                        if (work.Contains(nested)) throw new InvalidOperationException("Closed work yielded itself.");
                        work.Push(nested);
                        continue;
                    }
                    if (yielded is AsyncOperation operation) waiting = operation;
                    else if (yielded != null)
                        throw new InvalidOperationException("Closed work must yield null, AsyncOperation, or a nested IEnumerator.");
                    break;
                }
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                return false;
            }
        }

        void Dispose(IEnumerator step)
        {
            try { (step as IDisposable)?.Dispose(); }
            catch (Exception error) { Debug.LogException(error, this); }
        }

        void DisposeWork()
        {
            while (work.Count > 0) Dispose(work.Pop());
        }

        void Complete(bool success)
        {
            active = null;
            var callback = completion;
            completion = null;
            callback?.Invoke(success);
        }

        void OnDisable()
        {
            if (!IsRunning) return;
            StopAllCoroutines();
            DisposeWork();
            eyesClosed = false;
            if (fader != null && fader.Alpha > 0.001f && FinalePlayer.Camera != null) fader.FadeIn(0f).MoveNext();
            Complete(false);
        }
    }
}
