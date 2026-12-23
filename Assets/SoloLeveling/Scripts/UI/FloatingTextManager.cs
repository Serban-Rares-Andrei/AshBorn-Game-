using UnityEngine;
using UnityEngine.UI;

namespace SoloLeveling.UI
{
    public class FloatingDamageItem : MonoBehaviour
    {
        public Vector3 velocity;
        public float lifetime = 0.72f;
        public Text label;

        private float _timer;
        private Camera _cam;
        private Color _baseColor;

        private void Start()
        {
            _cam = Camera.main;
            if (label != null) _baseColor = label.color;
        }

        private void Update()
        {
            _timer += Time.deltaTime;
            velocity.y -= 2.6f * Time.deltaTime;
            transform.position += velocity * Time.deltaTime;

            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position);
            }

            if (label != null)
            {
                float alpha = 1f - Mathf.Clamp01((_timer - lifetime * 0.4f) / (lifetime * 0.6f));
                label.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);
            }

            if (_timer >= lifetime)
            {
                Destroy(gameObject);
            }
        }
    }

    public static class FloatingTextManager
    {
        private static Font _cachedFont;

        public static void SpawnDamage(Vector3 worldPos, float amount, bool isCrit, string suffix = "")
        {
            string text = $"{Mathf.Max(1, Mathf.RoundToInt(amount))}{suffix}";
            Color col = isCrit ? new Color(0.95f, 0.80f, 0.40f) : new Color(0.92f, 0.90f, 0.85f);
            SpawnText(worldPos, text, col, isCrit ? 22 : 17);
        }

        public static void SpawnText(Vector3 worldPos, string content, Color color, int ptSize = 18)
        {
            if (_cachedFont == null)
            {
                _cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_cachedFont == null) _cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            var go = new GameObject("FloatingPopup");
            go.transform.position = worldPos + new Vector3(Random.Range(-0.25f, 0.25f), 0.3f, Random.Range(-0.25f, 0.25f));
            // High-DPI downscaled world canvas for razor-sharp, non-blocky floating numbers
            go.transform.localScale = Vector3.one * 0.0032f;

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(600, 140);

            var txtGo = new GameObject("Label");
            txtGo.transform.SetParent(go.transform, false);
            var txtRect = txtGo.AddComponent<RectTransform>();
            txtRect.sizeDelta = new Vector2(600, 140);

            var txt = txtGo.AddComponent<Text>();
            txt.font = _cachedFont;
            txt.text = content;
            txt.fontSize = ptSize * 3;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;

            var sh = txtGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
            sh.effectDistance = new Vector2(2f, -2f);

            var item = go.AddComponent<FloatingDamageItem>();
            item.label = txt;
            item.velocity = new Vector3(Random.Range(-0.45f, 0.45f), 1.9f, Random.Range(-0.45f, 0.45f));
        }
    }
}
