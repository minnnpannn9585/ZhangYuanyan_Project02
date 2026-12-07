using UnityEngine;

/// <summary>Plays a short rotation and scale pulse on three concentric UI rings.</summary>
[DisallowMultipleComponent]
public sealed class SelectionRingFeedback : MonoBehaviour
{
    [SerializeField] private RectTransform outerRing;
    [SerializeField] private RectTransform middleRing;
    [SerializeField] private RectTransform coreRing;

    private const float Duration = 0.48f;
    private const float OuterTurnDuration = 0.88f;
    private const float MiddleTurnDuration = 0.76f;
    private Layer outer;
    private Layer middle;
    private Layer core;
    private float startTime;
    private float turn;
    private float amplitude;
    private bool playing;
    private bool fullTurn;

    private void Awake()
    {
        outer = new Layer(outerRing);
        middle = new Layer(middleRing);
        core = new Layer(coreRing);
    }

    public void Play(float direction, float strength)
    {
        if (!isActiveAndEnabled || strength <= 0f)
            return;

        fullTurn = false;
        // A second click starts at the pose the previous click has reached.
        outer.CaptureStart();
        middle.CaptureStart();
        core.CaptureStart();
        turn = Mathf.Sign(direction);
        amplitude = Mathf.Min(strength, 1.5f);
        startTime = Time.unscaledTime;
        playing = true;
    }

    public void PlayFullTurn(float strength)
    {
        if (!isActiveAndEnabled || strength <= 0f)
            return;

        outer.QueueTurn(360f);
        middle.QueueTurn(-360f);
        core.CaptureStart();
        fullTurn = true;
        amplitude = Mathf.Min(strength, 1.5f);
        startTime = Time.unscaledTime;
        playing = true;
    }

    private void Update()
    {
        if (!playing)
            return;

        float elapsed = Time.unscaledTime - startTime;
        if (fullTurn)
        {
            if (elapsed >= OuterTurnDuration)
            {
                Restore();
                return;
            }

            outer.SampleTurn(elapsed / OuterTurnDuration, 0.12f * amplitude);
            middle.SampleTurn(elapsed / MiddleTurnDuration, -0.075f * amplitude);
            core.Sample(Mathf.Clamp01(elapsed / Duration), 0.23f, 12f * amplitude, 0.14f * amplitude);
            return;
        }

        float t = elapsed / Duration;
        if (t >= 1f)
        {
            Restore();
            return;
        }

        outer.Sample(t, 0.40f, 32f * turn * amplitude, 0.08f * amplitude);
        middle.Sample(t, 0.32f, -20f * turn * amplitude, -0.045f * amplitude);
        core.Sample(t, 0.23f, 12f * turn * amplitude, 0.14f * amplitude);
    }

    private void OnDisable() => Restore();

    private void Restore()
    {
        playing = false;
        outer?.Restore();
        middle?.Restore();
        core?.Restore();
    }

    private sealed class Layer
    {
        private readonly RectTransform rect;
        private readonly Vector3 restScale;
        private readonly Quaternion restRotation;
        private Vector3 startScale;
        private Quaternion startRotation;
        private float currentAngle;
        private float startAngle;
        private float targetAngle;

        public Layer(RectTransform rect)
        {
            this.rect = rect;
            if (rect == null)
                return;

            restScale = rect.localScale;
            restRotation = rect.localRotation;
        }

        public void CaptureStart()
        {
            if (rect == null)
                return;

            startScale = rect.localScale;
            startRotation = rect.localRotation;
        }

        public void QueueTurn(float degrees)
        {
            CaptureStart();
            startAngle = currentAngle;
            targetAngle += degrees;
        }

        public void SampleTurn(float time, float scaleDelta)
        {
            if (rect == null)
                return;

            float t = Mathf.Clamp01(time);
            float travel = Mathf.SmoothStep(0f, 1f, t);
            // Six rounded detents vary the angular speed without interrupting the turn.
            float teeth = travel * 6f;
            float tooth = Mathf.Floor(teeth);
            float detents = (tooth + Mathf.SmoothStep(0f, 1f, teeth - tooth)) / 6f;
            currentAngle = Mathf.Lerp(startAngle, targetAngle, Mathf.Lerp(travel, detents, 0.72f));
            rect.localRotation = restRotation * Quaternion.AngleAxis(currentAngle, Vector3.forward);

            float pulse = Mathf.Sin(Mathf.PI * t);
            Vector3 scale = Vector3.Lerp(startScale, restScale, Mathf.Clamp01(t * 3f));
            rect.localScale = Vector3.Scale(scale, new Vector3(1f + pulse * scaleDelta, 1f + pulse * scaleDelta, 1f));
        }

        public void Sample(float t, float peak, float angle, float scaleDelta)
        {
            if (rect == null)
                return;

            // Both halves meet at the same peak, so repeated clicks stay bounded.
            bool attack = t < peak;
            float phase = attack ? t / peak : (1f - t) / (1f - peak);
            float blend = Mathf.SmoothStep(0f, 1f, phase);
            Quaternion peakRotation = restRotation * Quaternion.AngleAxis(angle, Vector3.forward);
            Vector3 peakScale = Vector3.Scale(restScale, new Vector3(1f + scaleDelta, 1f + scaleDelta, 1f));
            rect.localRotation = Quaternion.Slerp(attack ? startRotation : restRotation, peakRotation, blend);
            rect.localScale = Vector3.Lerp(attack ? startScale : restScale, peakScale, blend);
        }

        public void Restore()
        {
            if (rect == null)
                return;

            rect.localRotation = restRotation;
            rect.localScale = restScale;
            currentAngle = startAngle = targetAngle = 0f;
        }
    }
}
