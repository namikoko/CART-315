using UnityEngine;

namespace PinkBackrooms
{
    /// The laptop propped up on the table: a live mukbang. A girl in a pink room eating, filmed by a hidden
    /// camera far under the kitchen, with a chat that says what the notes say. She eats in sync with you,
    /// stops when you stop, turns and leans into the lens, then the feed cuts to you from behind.
    public class MukbangScreen : MonoBehaviour
    {
        public Renderer screen;
        public StreamerPuppet streamer;
        [Tooltip("Films the streamer's room. Renders into the laptop screen only while the stream is on.")]
        public Camera streamCam;
        public Renderer chat;
        public Texture chatPiggy;
        public float chatSpeed = 0.035f;
        public AudioSource speaker;
        [Tooltip("The stream's own sound: her eating close to the mic, through laptop speakers. Loops while it plays.")]
        public AudioClip streamLoop;
        public AudioClip[] chews = new AudioClip[0];
        public Light glow;
        [Tooltip("Behind and above the chair, looking at the back of her head. Only on for the cut.")]
        public Camera webcam;
        [Tooltip("How frantic it is. The binge drives this from 4 up to 14.")]
        public float fps = 4f;

        private bool _playing;
        private float _nextChew, _chatScroll;
        private RenderTexture _rt, _camRt;
        private Material _chatMat;

        private void Awake()
        {
            if (streamCam)
            {
                _rt = new RenderTexture(768, 512, 24) { antiAliasing = 4, filterMode = FilterMode.Bilinear };
                streamCam.targetTexture = _rt;
                streamCam.enabled = false;
            }
            if (webcam)
            {
                _camRt = new RenderTexture(320, 240, 16) { filterMode = FilterMode.Point };
                webcam.targetTexture = _camRt;
                webcam.enabled = false;
            }
            if (chat) _chatMat = chat.material;
        }

        private void Start()
        {
            Off();
            if (glow) glow.enabled = false;
        }

        public void Play()
        {
            _playing = true;
            if (glow) glow.enabled = true;
            if (streamCam) { streamCam.enabled = true; KitchenUtil.SetScreen(screen, _rt, 1.0f); }
            if (speaker && streamLoop) { speaker.clip = streamLoop; speaker.loop = true; speaker.Play(); }
            _nextChew = 1f;
        }

        private void Update()
        {
            if (!_playing) return;
            float k = Mathf.InverseLerp(4f, 14f, fps);
            if (streamer) streamer.speed = Mathf.Lerp(1f, 3.2f, k);
            // chat goes faster the worse it gets
            _chatScroll += Time.deltaTime * chatSpeed * Mathf.Lerp(1f, 6f, k);
            if (_chatMat) _chatMat.SetTextureOffset("_BaseMap", new Vector2(0, -_chatScroll));
            _nextChew -= Time.deltaTime;
            if (_nextChew <= 0 && speaker && chews.Length > 0)
            {
                speaker.PlayOneShot(chews[Random.Range(0, chews.Length)], 0.35f);
                _nextChew = Random.Range(1.2f, 2.2f) / Mathf.Lerp(1f, 2.5f, k);
            }
        }

        /// Called on each of your bites: she bites with you.
        public void Bite()
        {
            if (streamer) streamer.Bite();
            if (speaker && chews.Length > 0) speaker.PlayOneShot(chews[Random.Range(0, chews.Length)], 0.5f);
        }

        /// The stream pauses: she stops dead mid-whatever. The chat stops too.
        public void Freeze()
        {
            _playing = false;
            if (speaker) speaker.Stop();
            if (streamer) streamer.Freeze();
        }

        /// She turns to the lens, leans in, the camera pushes in on her face. The chat is all one word.
        public void Stare()
        {
            if (streamer) streamer.Stare();
            if (_chatMat && chatPiggy) { _chatMat.SetTexture("_BaseMap", chatPiggy); _chatMat.SetTexture("_EmissionMap", chatPiggy); }
            if (streamCam && !streamCam.enabled) { streamCam.enabled = true; KitchenUtil.SetScreen(screen, _rt, 1.0f); }
        }

        public void ShowWebcam()
        {
            if (!webcam) return;
            if (streamCam) streamCam.enabled = false;
            webcam.enabled = true;
            KitchenUtil.SetScreen(screen, _camRt, 1.1f);
        }

        public void Off()
        {
            _playing = false;
            if (streamCam) streamCam.enabled = false;
            if (webcam) webcam.enabled = false;
            KitchenUtil.SetScreen(screen, null, 0f);
            if (glow) glow.enabled = false;
        }

        private void OnDestroy()
        {
            if (_rt) _rt.Release();
            if (_camRt) _camRt.Release();
        }
    }
}
