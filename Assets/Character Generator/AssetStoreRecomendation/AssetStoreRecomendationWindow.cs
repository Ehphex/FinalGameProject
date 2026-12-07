using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Video;

namespace AssetStoreRecomendation
{
    /// <summary>Slideshow of recommended Asset Store products. Opens on every Unity start (see the data asset).</summary>
    public class AssetStoreRecomendationWindow : EditorWindow
    {
        const string StartupKey = "AssetStoreRecomendation.Shown";
        const string DataFolder = "Assets/Character Generator/AssetStoreRecomendation";
        const string DataPath = DataFolder + "/AssetStoreRecomendationData.asset";

        static readonly Color Bg = new Color(0.13f, 0.14f, 0.16f);
        static readonly Color Card = new Color(0.18f, 0.19f, 0.22f);
        static readonly Color Green = new Color(0.20f, 0.72f, 0.33f);
        static readonly Color GreenHover = new Color(0.26f, 0.80f, 0.40f);
        static readonly Color Accent = new Color(0.30f, 0.62f, 1f);

        AssetStoreRecomendationData data;
        int index;
        double nextSwitch;
        readonly Dictionary<string, Texture2D> thumbs = new Dictionary<string, Texture2D>();
        readonly HashSet<string> loading = new HashSet<string>();

        // In-editor video (only for products with a direct videoFileUrl)
        GameObject playerGo;
        VideoPlayer player;
        RenderTexture videoTex;
        string playingUrl;

        GUIStyle titleStyle, descStyle, greenBtn, navBtn, closeBtn, playStyle;

        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            if (SessionState.GetBool(StartupKey, false)) return; // survives domain reloads: once per editor session
            SessionState.SetBool(StartupKey, true);
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;
                var d = LoadData();
                if (d != null && d.showOnStartup) Open();
            };
        }

        [MenuItem("Tools/Character Generator/Asset Store Recommendations")]
        static void Open()
        {
            var w = GetWindow<AssetStoreRecomendationWindow>(true, "Asset Store Recommendations", true);
            w.minSize = new Vector2(760, 640);
            var main = EditorGUIUtility.GetMainWindowPosition();
            var size = new Vector2(820, 700);
            w.position = new Rect(main.center.x - size.x / 2, main.center.y - size.y / 2, size.x, size.y);
            w.Show();
        }

        static AssetStoreRecomendationData LoadData()
        {
            var d = AssetDatabase.LoadAssetAtPath<AssetStoreRecomendationData>(DataPath);
            if (d != null) return d;
            if (!AssetDatabase.IsValidFolder(DataFolder)) return null;
            d = CreateInstance<AssetStoreRecomendationData>();
            d.ResetToDefaults();
            AssetDatabase.CreateAsset(d, DataPath);
            AssetDatabase.SaveAssets();
            return d;
        }

        void OnEnable()
        {
            data = LoadData();
            nextSwitch = EditorApplication.timeSinceStartup + (data != null ? data.autoAdvanceSeconds : 0);
            EditorApplication.update += Tick;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            StopVideo();
        }

        void Tick()
        {
            if (playingUrl != null) { Repaint(); return; } // keep video frames flowing, no auto-advance while watching
            if (data == null || data.products.Count < 2 || data.autoAdvanceSeconds <= 0) return;
            if (EditorApplication.timeSinceStartup < nextSwitch) return;
            Go(index + 1);
            Repaint();
        }

        void Go(int i)
        {
            StopVideo();
            int n = data.products.Count;
            index = ((i % n) + n) % n;
            nextSwitch = EditorApplication.timeSinceStartup + data.autoAdvanceSeconds;
        }

        void InitStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            titleStyle.normal.textColor = Color.white;
            descStyle = new GUIStyle(EditorStyles.wordWrappedLabel) { fontSize = 14, alignment = TextAnchor.UpperCenter };
            descStyle.normal.textColor = new Color(0.82f, 0.84f, 0.88f);

            greenBtn = new GUIStyle(GUI.skin.button) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            navBtn = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold };
            closeBtn = new GUIStyle(GUI.skin.button) { fontSize = 13 };
            playStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            playStyle.normal.textColor = Color.white;
        }

        void OnGUI()
        {
            InitStyles();
            if (data == null) data = LoadData();
            EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), Bg);
            if (data == null || data.products.Count == 0)
            {
                EditorGUILayout.HelpBox("No recommendations configured.", MessageType.Info);
                if (GUILayout.Button("Close")) Close();
                return;
            }
            index = Mathf.Clamp(index, 0, data.products.Count - 1);
            var p = data.products[index];

            // Hovering the window pauses auto-advance so a button is not swapped from under the cursor.
            if (mouseOverWindow == this) nextSwitch = EditorApplication.timeSinceStartup + data.autoAdvanceSeconds;

            const float pad = 24f;
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(pad);
                using (new GUILayout.VerticalScope())
                {
                    GUILayout.Space(16);
                    GUILayout.Label("RECOMMENDED FOR YOU", new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Accent } });
                    GUILayout.Label(p.title, titleStyle);
                    GUILayout.Space(10);

                    DrawVideo(p);
                    GUILayout.Space(10);
                    DrawNav();
                    GUILayout.Space(10);
                    GUILayout.Label(p.description, descStyle);

                    GUILayout.FlexibleSpace();
                    DrawGreenButton(p);
                    GUILayout.Space(8);
                    if (GUILayout.Button("Close", closeBtn, GUILayout.Height(30))) Close();
                    GUILayout.Space(6);
                    EditorGUI.BeginChangeCheck();
                    bool hide = EditorGUILayout.ToggleLeft("Don't show on startup", !data.showOnStartup);
                    if (EditorGUI.EndChangeCheck())
                    {
                        data.showOnStartup = !hide;
                        EditorUtility.SetDirty(data);
                        AssetDatabase.SaveAssetIfDirty(data);
                    }
                    GUILayout.Space(14);
                }
                GUILayout.Space(pad);
            }
        }

        void DrawNav()
        {
            using (new GUILayout.HorizontalScope())
            {
                if (GUILayout.Button("◀", navBtn, GUILayout.Width(44), GUILayout.Height(30))) Go(index - 1);
                GUILayout.FlexibleSpace();
                // page dots
                int n = data.products.Count;
                Rect dots = GUILayoutUtility.GetRect(n * 22f, 30f, GUILayout.Width(n * 22f));
                for (int i = 0; i < n; i++)
                {
                    var r = new Rect(dots.x + i * 22f + 5f, dots.center.y - 6f, 12f, 12f);
                    var c = i == index ? Green : new Color(1, 1, 1, 0.25f);
                    GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 6f);
                    EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
                    if (GUI.Button(new Rect(r.x - 4, r.y - 4, 20, 20), GUIContent.none, GUIStyle.none)) Go(i);
                }
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("▶", navBtn, GUILayout.Width(44), GUILayout.Height(30))) Go(index + 1);
            }
        }

        void DrawGreenButton(RecommendedProduct p)
        {
            Rect r = GUILayoutUtility.GetRect(10, 46, GUILayout.ExpandWidth(true));
            bool enabled = !string.IsNullOrEmpty(p.assetStoreUrl);
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            Color c = !enabled ? Color.gray : hover ? GreenHover : Green;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, 8f);
            var style = new GUIStyle(greenBtn) { normal = { textColor = Color.white } };
            GUI.Label(r, "Open in Asset Store", style);
            if (enabled)
            {
                EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) Application.OpenURL(p.assetStoreUrl);
            }
        }

        void DrawVideo(RecommendedProduct p)
        {
            float w = position.width - 48f;
            float h = Mathf.Min(w * 9f / 16f, position.height - 380f);
            Rect r = GUILayoutUtility.GetRect(10, h, GUILayout.ExpandWidth(true), GUILayout.Height(h));
            EditorGUI.DrawRect(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Card);
            EditorGUI.DrawRect(r, Color.black);

            string id = AssetStoreRecomendationData.GetYoutubeId(p.youtubeUrl);
            bool hasFile = !string.IsNullOrEmpty(p.videoFileUrl);

            if (hasFile && playingUrl == p.videoFileUrl && videoTex != null)
            {
                GUI.DrawTexture(r, videoTex, ScaleMode.ScaleToFit);
                var stop = new Rect(r.xMax - 70, r.y + 8, 62, 24);
                if (GUI.Button(stop, "Stop")) StopVideo();
                return;
            }

            Texture2D tex = null;
            if (id != null && !thumbs.TryGetValue(id, out tex)) StartLoad(id);
            if (tex != null) GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit);
            else GUI.Label(r, id == null ? "No video" : "Loading preview...", EditorStyles.centeredGreyMiniLabel);

            if (id == null && !hasFile) return;
            var play = new Rect(r.center.x - 36, r.center.y - 26, 72, 52);
            bool hover = r.Contains(Event.current.mousePosition);
            GUI.DrawTexture(play, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, hover ? new Color(0.9f, 0.1f, 0.1f, 0.95f) : new Color(0, 0, 0, 0.7f), 0, 12f);
            GUI.Label(play, "▶", playStyle);
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (GUI.Button(r, new GUIContent("", hasFile ? "Play" : "Watch on YouTube"), GUIStyle.none))
            {
                if (hasFile) PlayVideo(p.videoFileUrl);
                else Application.OpenURL(p.youtubeUrl);
            }
        }

        void PlayVideo(string url)
        {
            StopVideo();
            playerGo = new GameObject("AssetStoreRecomendationVideo") { hideFlags = HideFlags.HideAndDontSave };
            player = playerGo.AddComponent<VideoPlayer>();
            videoTex = new RenderTexture(1280, 720, 0);
            player.playOnAwake = false;
            player.source = VideoSource.Url;
            player.url = url;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = videoTex;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.isLooping = true;
            player.errorReceived += (_, msg) => { Debug.LogWarning("[AssetStoreRecomendation] Video error: " + msg); StopVideo(); };
            player.Play();
            playingUrl = url;
        }

        void StopVideo()
        {
            playingUrl = null;
            if (playerGo != null) DestroyImmediate(playerGo);
            if (videoTex != null) { videoTex.Release(); DestroyImmediate(videoTex); }
            playerGo = null; player = null; videoTex = null;
        }

        void StartLoad(string id)
        {
            if (!loading.Add(id)) return;
            var req = UnityWebRequestTexture.GetTexture($"https://img.youtube.com/vi/{id}/hqdefault.jpg");
            var op = req.SendWebRequest();
            op.completed += _ =>
            {
                if (req.result == UnityWebRequest.Result.Success)
                    thumbs[id] = DownloadHandlerTexture.GetContent(req);
                req.Dispose();
                Repaint();
            };
        }
    }
}
