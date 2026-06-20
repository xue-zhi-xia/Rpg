using UnityEditor;
using UnityEngine;

namespace Ximocy.Tina
{
    [CustomEditor(typeof(TinaSceneObject))]
    public class TinaSceneObjectEditor : UnityEditor.Editor
    {
        private SerializedProperty _displayName;
        private SerializedProperty _objectType;
        private SerializedProperty _objectId;
        private SerializedProperty _description;
        private SerializedProperty _properties;
        private SerializedProperty _contextTextTemplate;
        private SerializedProperty _rangeDescriptions;
        private SerializedProperty _interactable;
        private SerializedProperty _interactionRange;
        private SerializedProperty _actions;

        private void OnEnable()
        {
            _displayName = serializedObject.FindProperty("displayName");
            _objectType = serializedObject.FindProperty("objectType");
            _objectId = serializedObject.FindProperty("_objectId");
            _description = serializedObject.FindProperty("description");
            _properties = serializedObject.FindProperty("properties");
            _contextTextTemplate = serializedObject.FindProperty("contextTextTemplate");
            _rangeDescriptions = serializedObject.FindProperty("rangeDescriptions");
            _interactable = serializedObject.FindProperty("interactable");
            _interactionRange = serializedObject.FindProperty("interactionRange");
            _actions = serializedObject.FindProperty("actions");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var obj = (TinaSceneObject)target;

            // ============ Identity ============
            EditorGUILayout.LabelField("Identity", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_displayName, new GUIContent("Display Name"));
            EditorGUILayout.PropertyField(_objectType, new GUIContent("Object Type"));
            EditorGUILayout.HelpBox(
                "决定 AI 对物件的认知分类和 Registry 窗口排序。\n" +
                "Door/Chest/Switch/NPC → 高优先级  |  Item/Decoration/Custom → 低优先级",
                MessageType.None);

            // ID 预览（只读）
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.PropertyField(_objectId, new GUIContent("Object ID"));
            EditorGUI.EndDisabledGroup();

            if (string.IsNullOrEmpty(obj.ObjectId))
            {
                EditorGUILayout.HelpBox($"预览 ID: {obj.PreviewObjectId()}", MessageType.None);
            }

            EditorGUILayout.PropertyField(_description, new GUIContent("Description"));
            EditorGUILayout.PropertyField(_properties, new GUIContent("Properties"), true);

            EditorGUILayout.Space();

            // ============ AI Context ============
            EditorGUILayout.LabelField("AI Context", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_contextTextTemplate, new GUIContent("Context Text Template"));
            EditorGUILayout.HelpBox(
                "{name}=名称  {desc}=描述（自动使用距离分级描述）  {type}=类型  {id}=唯一ID\n" +
                "{pos}=世界坐标  {dir}=方位+距离  {dist}=纯距离  {props}=属性\n" +
                "默认: 宝箱: 一个古老的木箱（前方约5.0m）",
                MessageType.None);

            EditorGUILayout.PropertyField(_rangeDescriptions, new GUIContent("Range Descriptions"), true);
            EditorGUILayout.HelpBox(
                "距离分级描述。Agent 离物件越近，{desc} 占位符会显示越详细的描述。\n" +
                "例如：4m → \"上面有一张纸\"，1m → \"上面有一封信\"。\n" +
                "自动选择 maxDistance 最大但仍 >= 实际距离的条目。",
                MessageType.Info);

            EditorGUILayout.HelpBox(
                "感知范围由 TinaAgent 的 observationBox 子物体 Cube 控制，\n" +
                "不再在物件上单独配置。",
                MessageType.Info);

            // 模板预览
            if (Application.isPlaying)
            {
                EditorGUILayout.HelpBox($"Preview: {obj.GetContextText()}", MessageType.None);
            }

            EditorGUILayout.Space();

            // ============ Interaction ============
            EditorGUILayout.LabelField("Interaction — 如何交互", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_interactable, new GUIContent("Interactable"));

            if (_interactable.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(_interactionRange, new GUIContent("Interaction Range (m)"));
                EditorGUILayout.PropertyField(_actions, new GUIContent("Actions"), true);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space();

            // ============ Editor Tools ============
            EditorGUILayout.LabelField("Editor Tools", EditorStyles.boldLabel);
            if (GUILayout.Button("重新分配 Object ID"))
            {
                Undo.RecordObject(obj, "Assign TinaSceneObject ID");
                obj.EditorAssignId();
                EditorUtility.SetDirty(obj);
            }

            serializedObject.ApplyModifiedProperties();
        }

        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        private static void DrawGizmos(TinaSceneObject obj, GizmoType gizmoType)
        {
            if (obj == null) return;

            bool isSelected = (gizmoType & GizmoType.Selected) != 0;
            Vector3 pos = obj.transform.position;

            // 观察范围不再由物件控制，由 TinaAgent 统一绘制
            // 仅绘制交互范围
            if (obj.interactable && isSelected)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.5f);
                Gizmos.DrawWireSphere(pos, obj.interactionRange);
            }

            // 显示名称标签
            if (isSelected)
            {
                UnityEditor.Handles.Label(pos + Vector3.up * 0.5f,
                    $"[{obj.objectType}] {obj.displayName}\n{obj.ObjectId}",
                    new GUIStyle(GUI.skin.label)
                    {
                        normal = { textColor = Color.white },
                        alignment = TextAnchor.LowerCenter,
                        fontSize = 12
                    });
            }
        }
    }
}