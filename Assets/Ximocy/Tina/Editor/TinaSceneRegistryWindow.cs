using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ximocy.Tina
{
    /// <summary>
    /// Tina 场景物件注册表可视化窗口。
    /// 菜单栏: Window > Tina > Scene Object Registry
    /// 支持搜索、按类型过滤、双击跳转。
    /// </summary>
    public class TinaSceneRegistryWindow : EditorWindow
    {
        private string _searchFilter = "";
        private SceneObjectType? _typeFilter = null;
        private Vector2 _scrollPos;
        private List<TinaSceneObject> _allObjects = new List<TinaSceneObject>();
        private bool _needsRefresh = true;

        [MenuItem("Window/Tina/Scene Object Registry")]
        public static void ShowWindow()
        {
            var window = GetWindow<TinaSceneRegistryWindow>("Tina Scene Registry");
            window.minSize = new Vector2(500, 300);
            window.Show();
        }

        private void OnEnable()
        {
            _needsRefresh = true;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            _needsRefresh = true;
        }

        private void OnGUI()
        {
            // Toolbar
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            _searchFilter = EditorGUILayout.TextField(_searchFilter, EditorStyles.toolbarSearchField);

            EditorGUI.BeginChangeCheck();
            _typeFilter = (SceneObjectType?)EditorGUILayout.EnumPopup(_typeFilter ?? default, GUILayout.Width(100));
            if (EditorGUI.EndChangeCheck())
            {
                // Toggle off if clicking same type again
                if (_typeFilter.HasValue)
                    _typeFilter = null;
            }

            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(60)))
                _needsRefresh = true;

            if (GUILayout.Button("Clear Filter", EditorStyles.toolbarButton, GUILayout.Width(80)))
            {
                _searchFilter = "";
                _typeFilter = null;
            }
            EditorGUILayout.EndHorizontal();

            // Refresh data
            if (_needsRefresh)
            {
                RefreshData();
                _needsRefresh = false;
            }

            // Headers
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Object ID", EditorStyles.boldLabel, GUILayout.Width(160));
            EditorGUILayout.LabelField("Name", EditorStyles.boldLabel, GUILayout.Width(120));
            EditorGUILayout.LabelField("Type", EditorStyles.boldLabel, GUILayout.Width(70));
            EditorGUILayout.LabelField("Interactable", EditorStyles.boldLabel, GUILayout.Width(80));
            EditorGUILayout.LabelField("Scene", EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(2);

            // Filtered list
            var filtered = GetFiltered();
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            foreach (var obj in filtered)
            {
                DrawRow(obj);
            }

            EditorGUILayout.EndScrollView();

            // Footer
            EditorGUILayout.Space();
            EditorGUILayout.LabelField($"Total: {_allObjects.Count} objects | Displaying: {filtered.Count}",
                EditorStyles.miniLabel);
        }

        private void DrawRow(TinaSceneObject obj)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);

            // ID（可点击）
            if (GUILayout.Button(obj.ObjectId, EditorStyles.linkLabel, GUILayout.Width(160)))
            {
                Selection.activeGameObject = obj.gameObject;
                EditorGUIUtility.PingObject(obj.gameObject);
            }

            // Name
            EditorGUILayout.LabelField(obj.displayName, GUILayout.Width(120));

            // Type with color
            var typeColor = GetTypeColor(obj.objectType);
            var prevColor = GUI.color;
            GUI.color = typeColor;
            EditorGUILayout.LabelField(obj.objectType.ToString(), GUILayout.Width(70));
            GUI.color = prevColor;

            // Interactable
            var interactableIcon = obj.interactable ? "✓" : "—";
            EditorGUILayout.LabelField(interactableIcon, GUILayout.Width(80));

            // Scene name
            string sceneName = obj.gameObject.scene.name;
            EditorGUILayout.LabelField(sceneName);

            EditorGUILayout.EndHorizontal();
        }

        private List<TinaSceneObject> GetFiltered()
        {
            var results = new List<TinaSceneObject>();
            foreach (var obj in _allObjects)
            {
                if (obj == null) continue;

                // 类型过滤
                if (_typeFilter.HasValue && obj.objectType != _typeFilter.Value)
                    continue;

                // 搜索过滤（ID、名称、描述）
                if (!string.IsNullOrEmpty(_searchFilter))
                {
                    var filter = _searchFilter.ToLower();
                    if (!obj.ObjectId.ToLower().Contains(filter) &&
                        !obj.displayName.ToLower().Contains(filter) &&
                        !obj.description.ToLower().Contains(filter))
                        continue;
                }

                results.Add(obj);
            }
            return results;
        }

        private void RefreshData()
        {
            _allObjects.Clear();
            var objects = FindObjectsOfType<TinaSceneObject>();
            _allObjects.AddRange(objects);
            _allObjects.Sort((a, b) =>
            {
                int typeCompare = a.objectType.CompareTo(b.objectType);
                if (typeCompare != 0) return typeCompare;
                return string.Compare(a.ObjectId, b.ObjectId, StringComparison.OrdinalIgnoreCase);
            });
        }

        private static Color GetTypeColor(SceneObjectType type)
        {
            switch (type)
            {
                case SceneObjectType.Door:       return new Color(0.8f, 0.5f, 0.2f);
                case SceneObjectType.Chest:      return new Color(0.8f, 0.7f, 0.1f);
                case SceneObjectType.Switch:     return new Color(0.5f, 0.5f, 0.8f);
                case SceneObjectType.NPC:        return new Color(0.3f, 0.8f, 0.4f);
                case SceneObjectType.Item:       return new Color(0.4f, 0.7f, 0.9f);
                case SceneObjectType.Decoration: return new Color(0.6f, 0.6f, 0.6f);
                case SceneObjectType.Custom:     return new Color(0.7f, 0.3f, 0.7f);
                default:                         return Color.white;
            }
        }
    }
}