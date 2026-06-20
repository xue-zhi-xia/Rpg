#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Ximocy.Tina
{
    [CustomEditor(typeof(TinaAgent))]
    public class TinaAgentEditor : Editor
    {
        private SerializedProperty _externalGlobal;
        private SerializedProperty _promptSource;
        private SerializedProperty _systemPrompt;
        private SerializedProperty _promptFile;
        private SerializedProperty _contextEntries;
        private SerializedProperty _streamChunkHandlers;
        private SerializedProperty _toolEntries;
        private SerializedProperty _conditionGroups;
        private SerializedProperty _keywordActions;
        private SerializedProperty _observationBox;
        private SerializedProperty _interactionBox;
        private SerializedProperty _sceneObjectLayer;
        private SerializedProperty _perceptionObstacleLayer;
        private SerializedProperty _requireInCameraView;
        private SerializedProperty _perceptionCamera;
        private SerializedProperty _updateMode;
        private SerializedProperty _timerInterval;
        private SerializedProperty _maxIterations;
        private SerializedProperty _temperature;
        private SerializedProperty _maxTokens;

        // Foldout 状态
        private bool _foldLLM = true;
        private bool _foldPrompt = false;
        private bool _foldContext = false;
        private bool _foldStream = false;
        private bool _foldTools = false;
        private bool _foldConditions = false;
        private bool _foldKeywords = false;
        private bool _foldPerception = false;
        private bool _foldRuntime = false;
        private bool _foldRuntimeState = true;

        private void OnEnable()
        {
            _externalGlobal = serializedObject.FindProperty("externalGlobal");
            _promptSource = serializedObject.FindProperty("promptSource");
            _systemPrompt = serializedObject.FindProperty("systemPrompt");
            _promptFile = serializedObject.FindProperty("promptFile");
            _contextEntries = serializedObject.FindProperty("contextEntries");
            _streamChunkHandlers = serializedObject.FindProperty("streamChunkHandlers");
            _toolEntries = serializedObject.FindProperty("toolEntries");
            _conditionGroups = serializedObject.FindProperty("conditionGroups");
            _keywordActions = serializedObject.FindProperty("keywordActions");
            _observationBox = serializedObject.FindProperty("observationBox");
            _interactionBox = serializedObject.FindProperty("interactionBox");
            _sceneObjectLayer = serializedObject.FindProperty("sceneObjectLayer");
            _perceptionObstacleLayer = serializedObject.FindProperty("perceptionObstacleLayer");
            _requireInCameraView = serializedObject.FindProperty("requireInCameraView");
            _perceptionCamera = serializedObject.FindProperty("perceptionCamera");
            _updateMode = serializedObject.FindProperty("updateMode");
            _timerInterval = serializedObject.FindProperty("timerInterval");
            _maxIterations = serializedObject.FindProperty("maxIterations");
            _temperature = serializedObject.FindProperty("temperature");
            _maxTokens = serializedObject.FindProperty("maxTokens");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // === LLM 配置 ===
            _foldLLM = EditorGUILayout.Foldout(_foldLLM, "LLM 配置", true);
            if (_foldLLM)
            {
                EditorGUILayout.PropertyField(_externalGlobal);

                var existingGlobal = TinaLLMGlobal.Instance;
                if (existingGlobal != null)
                {
                    EditorGUILayout.HelpBox(
                        $"已有 TinaLLMGlobal: \"{existingGlobal.gameObject.name}\"\n" +
                        $"Model: {existingGlobal.API?.Model ?? "(未初始化)"}\n" +
                        $"BaseURL: {existingGlobal.API?.BaseUrl ?? ""}",
                        MessageType.Info);
                }
                else
                {
                    EditorGUILayout.HelpBox(
                        "场景中尚无 TinaLLMGlobal。运行时会自动创建。",
                        MessageType.Warning);
                    if (GUILayout.Button("创建 TinaLLMGlobal", GUILayout.Height(25)))
                    {
                        var go = new GameObject("TinaLLMGlobal");
                        go.AddComponent<TinaLLMGlobal>();
                        Undo.RegisterCreatedObjectUndo(go, "Create TinaLLMGlobal");
                        Selection.activeGameObject = go;
                    }
                }
            }
            EditorGUILayout.Space();

            // === System Prompt ===
            _foldPrompt = EditorGUILayout.Foldout(_foldPrompt, "System Prompt", true);
            if (_foldPrompt)
            {
                EditorGUILayout.PropertyField(_promptSource);
                if ((PromptSource)_promptSource.enumValueIndex == PromptSource.File)
                    EditorGUILayout.PropertyField(_promptFile);
                else
                    EditorGUILayout.PropertyField(_systemPrompt);
                EditorGUILayout.HelpBox("占位符: {{ENVIRONMENT}} {{SCENE_OBJECTS}} {{TIMELINE}} {{KEYWORD_ACTIONS}} {{TOOLS}}", MessageType.Info);
            }
            EditorGUILayout.Space();

            // === 环境信息注入 ===
            _foldContext = EditorGUILayout.Foldout(_foldContext, "环境信息注入", true);
            if (_foldContext)
            {
                DrawContextEntries();
                EditorGUILayout.HelpBox("也可: agent.contextBuilder = () => \"...\"", MessageType.Info);
            }
            EditorGUILayout.Space();

            // === 流式输出处理器 ===
            _foldStream = EditorGUILayout.Foldout(_foldStream, "流式输出处理器", true);
            if (_foldStream)
            {
                DrawStreamChunkHandlers();
                EditorGUILayout.HelpBox("子节点 OnTinaStreamChunk(StreamChunk) 方法自动生效。", MessageType.Info);
            }
            EditorGUILayout.Space();

            // === 工具列表 ===
            _foldTools = EditorGUILayout.Foldout(_foldTools, "行为 (Action)", true);
            if (_foldTools)
            {
                DrawToolEntries();
            }
            EditorGUILayout.Space();

            // === 条件组 ===
            _foldConditions = EditorGUILayout.Foldout(_foldConditions, "条件组 - 轮询", true);
            if (_foldConditions)
            {
                DrawConditionGroups();
            }
            EditorGUILayout.Space();

            // === 关键词动作 ===
            _foldKeywords = EditorGUILayout.Foldout(_foldKeywords, "关键词动作", true);
            if (_foldKeywords)
            {
                DrawKeywordActions();
            }
            EditorGUILayout.Space();

            // === Scene Perception ===
            _foldPerception = EditorGUILayout.Foldout(_foldPerception, "Scene Perception", true);
            if (_foldPerception)
            {
                EditorGUILayout.PropertyField(_observationBox);
                EditorGUILayout.PropertyField(_interactionBox);
                EditorGUILayout.PropertyField(_sceneObjectLayer);
                EditorGUILayout.PropertyField(_perceptionObstacleLayer);
                EditorGUILayout.PropertyField(_requireInCameraView);
                if (_requireInCameraView.boolValue)
                    EditorGUILayout.PropertyField(_perceptionCamera);
                EditorGUILayout.HelpBox(
                    "给 Agent 创建两个 Cube 子物体拖入，调 Scale 控制范围。",
                    MessageType.Info);
            }
            EditorGUILayout.Space();

            // === 运行控制 ===
            _foldRuntime = EditorGUILayout.Foldout(_foldRuntime, "运行控制", true);
            if (_foldRuntime)
            {
                EditorGUILayout.PropertyField(_updateMode);
                if ((UpdateMode)_updateMode.enumValueIndex == UpdateMode.Timer)
                    EditorGUILayout.PropertyField(_timerInterval);
                EditorGUILayout.PropertyField(_maxIterations);
                EditorGUILayout.PropertyField(_temperature);
                EditorGUILayout.PropertyField(_maxTokens);
            }
            EditorGUILayout.Space();

            // === 运行时状态 ===
            _foldRuntimeState = EditorGUILayout.Foldout(_foldRuntimeState, "运行时状态", true);
            if (_foldRuntimeState)
            {
                var agent = (TinaAgent)target;
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.Toggle("运行中", agent.IsRunning);
                EditorGUILayout.IntField("消息数", agent.Messages?.Count ?? 0);
                EditorGUILayout.IntField("Tokens", agent.TotalTokens);
                EditorGUILayout.TextField("最后回复", agent.LastResponse ?? "");
                EditorGUI.EndDisabledGroup();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Run", GUILayout.Height(30)))
                    agent.Run();
                if (GUILayout.Button("Reset", GUILayout.Height(30)))
                    agent.ResetConversation();
                EditorGUILayout.EndHorizontal();
            }

            serializedObject.ApplyModifiedProperties();
        }

        #region Context Entries

        private void DrawContextEntries()
        {
            for (int i = 0; i < _contextEntries.arraySize; i++)
            {
                var entry = _contextEntries.GetArrayElementAtIndex(i);
                var nameProp = entry.FindPropertyRelative("name");
                var componentProp = entry.FindPropertyRelative("component");
                var methodProp = entry.FindPropertyRelative("methodName");
                var updateModeProp = entry.FindPropertyRelative("updateMode");

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.PropertyField(nameProp, new GUIContent("名称"), GUILayout.Width(200));
                if (GUILayout.Button("删除", GUILayout.Width(40)))
                {
                    _contextEntries.DeleteArrayElementAtIndex(i);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    continue;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.PropertyField(componentProp, new GUIContent("组件"));
                var cmp = componentProp.objectReferenceValue as MonoBehaviour;
                if (cmp != null)
                {
                    DrawMethodDropdown(cmp, methodProp, "方法", GetReturnStringMethods);
                    EditorGUILayout.PropertyField(updateModeProp, new GUIContent("更新模式"));
                }
                else
                    EditorGUILayout.HelpBox("请拖入一个返回 string 的组件", MessageType.Warning);

                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("+ 添加环境信息源"))
                _contextEntries.arraySize++;

            EditorGUILayout.HelpBox("Once = 仅首次填充，Turn = 每次回合都更新。", MessageType.Info);
        }

        #endregion

        #region Stream Chunk Handlers

        private void DrawStreamChunkHandlers()
        {
            for (int i = 0; i < _streamChunkHandlers.arraySize; i++)
            {
                var handler = _streamChunkHandlers.GetArrayElementAtIndex(i);
                var componentProp = handler.FindPropertyRelative("component");
                var methodProp = handler.FindPropertyRelative("methodName");

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"处理器 {i}", EditorStyles.boldLabel, GUILayout.Width(60));
                if (GUILayout.Button("删除", GUILayout.Width(40)))
                {
                    _streamChunkHandlers.DeleteArrayElementAtIndex(i);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    continue;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.PropertyField(componentProp);
                var cmp = componentProp.objectReferenceValue as MonoBehaviour;
                if (cmp != null)
                    DrawMethodDropdown(cmp, methodProp, "方法", GetVoidStreamChunkMethods);

                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("+ 添加处理器"))
                _streamChunkHandlers.arraySize++;
        }

        #endregion

        #region Tool Entries

        private void DrawToolEntries()
        {
            for (int i = 0; i < _toolEntries.arraySize; i++)
            {
                var entry = _toolEntries.GetArrayElementAtIndex(i);
                var componentProp = entry.FindPropertyRelative("component");
                var methodNameProp = entry.FindPropertyRelative("methodName");
                var descProp = entry.FindPropertyRelative("description");

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"行为 {i}", EditorStyles.boldLabel, GUILayout.Width(50));
                if (GUILayout.Button("删除", GUILayout.Width(40)))
                {
                    _toolEntries.DeleteArrayElementAtIndex(i);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    continue;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.PropertyField(componentProp);
                var component = componentProp.objectReferenceValue as MonoBehaviour;
                if (component != null)
                {
                    DrawMethodDropdown(component, methodNameProp, "方法", GetAllPublicMethods);
                    if (!string.IsNullOrEmpty(methodNameProp.stringValue))
                    {
                        var method = component.GetType().GetMethod(methodNameProp.stringValue,
                            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                        if (method != null)
                        {
                            EditorGUILayout.LabelField("命名空间", $"{component.GetType().Name}_{methodNameProp.stringValue}");
                            var parameters = method.GetParameters();
                            if (parameters.Length > 0)
                            {
                                EditorGUILayout.LabelField("参数:", EditorStyles.miniLabel);
                                foreach (var p in parameters)
                                {
                                    string req = p.IsOptional ? "可选" : "必需";
                                    EditorGUILayout.LabelField($"  {p.Name}: {MapTypeName(p.ParameterType)} ({req})", EditorStyles.miniLabel);
                                }
                            }
                            else
                                EditorGUILayout.LabelField("参数: 无", EditorStyles.miniLabel);
                        }
                    }
                }
                else
                    EditorGUILayout.HelpBox("请拖入一个脚本组件", MessageType.Warning);

                EditorGUILayout.PropertyField(descProp);
                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("+ 添加行为"))
                _toolEntries.arraySize++;
        }

        #endregion

        #region Condition Groups

        private void DrawConditionGroups()
        {
            for (int i = 0; i < _conditionGroups.arraySize; i++)
            {
                var group = _conditionGroups.GetArrayElementAtIndex(i);
                var nameProp = group.FindPropertyRelative("name");
                var modeProp = group.FindPropertyRelative("mode");
                var priorityProp = group.FindPropertyRelative("priority");
                var conditionsProp = group.FindPropertyRelative("conditions");

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"条件组 {i}", EditorStyles.boldLabel, GUILayout.Width(60));
                if (GUILayout.Button("删除", GUILayout.Width(40)))
                {
                    _conditionGroups.DeleteArrayElementAtIndex(i);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    continue;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.PropertyField(nameProp);
                EditorGUILayout.PropertyField(modeProp);
                EditorGUILayout.PropertyField(priorityProp);

                EditorGUILayout.LabelField("条件:", EditorStyles.miniLabel);
                for (int j = 0; j < conditionsProp.arraySize; j++)
                {
                    var cond = conditionsProp.GetArrayElementAtIndex(j);
                    var condName = cond.FindPropertyRelative("name");
                    var condComponent = cond.FindPropertyRelative("component");
                    var condMethod = cond.FindPropertyRelative("methodName");

                    EditorGUILayout.BeginVertical("box");
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.PropertyField(condName, GUIContent.none);
                    if (GUILayout.Button("删除", GUILayout.Width(40)))
                    {
                        conditionsProp.DeleteArrayElementAtIndex(j);
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.EndVertical();
                        continue;
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.PropertyField(condComponent, new GUIContent("组件"));
                    var cmp = condComponent.objectReferenceValue as MonoBehaviour;
                    if (cmp != null)
                        DrawMethodDropdown(cmp, condMethod, "方法", GetReturnBoolOrTupleMethods);

                    EditorGUILayout.EndVertical();
                }

                if (GUILayout.Button("+ 条件"))
                    conditionsProp.arraySize++;

                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("+ 添加条件组"))
                _conditionGroups.arraySize++;
        }

        #endregion

        #region Keyword Actions

        private void DrawKeywordActions()
        {
            for (int i = 0; i < _keywordActions.arraySize; i++)
            {
                var entry = _keywordActions.GetArrayElementAtIndex(i);
                var keywordProp = entry.FindPropertyRelative("keyword");
                var matchModeProp = entry.FindPropertyRelative("matchMode");
                var actionsProp = entry.FindPropertyRelative("actions");

                EditorGUILayout.BeginVertical("box");
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"关键词 {i}", EditorStyles.boldLabel, GUILayout.Width(60));
                if (GUILayout.Button("删除", GUILayout.Width(40)))
                {
                    _keywordActions.DeleteArrayElementAtIndex(i);
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    continue;
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.PropertyField(keywordProp, new GUIContent("关键词"));
                EditorGUILayout.PropertyField(matchModeProp, new GUIContent("匹配模式"));

                var displayModeProp = entry.FindPropertyRelative("displayMode");
                EditorGUILayout.PropertyField(displayModeProp, new GUIContent("显示模式"));

                var descProp = entry.FindPropertyRelative("description");
                EditorGUILayout.PropertyField(descProp, new GUIContent("动作描述"));

                EditorGUILayout.LabelField("触发方法:", EditorStyles.miniLabel);
                for (int j = 0; j < actionsProp.arraySize; j++)
                {
                    var action = actionsProp.GetArrayElementAtIndex(j);
                    var actComponentProp = action.FindPropertyRelative("component");
                    var actMethodProp = action.FindPropertyRelative("methodName");

                    EditorGUILayout.BeginVertical("box");
                    EditorGUILayout.BeginHorizontal();
                    EditorGUILayout.LabelField($"方法 {j}", EditorStyles.miniLabel, GUILayout.Width(40));
                    if (GUILayout.Button("删除", GUILayout.Width(40)))
                    {
                        actionsProp.DeleteArrayElementAtIndex(j);
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.EndVertical();
                        continue;
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.PropertyField(actComponentProp, new GUIContent("组件"));
                    var cmp = actComponentProp.objectReferenceValue as MonoBehaviour;
                    if (cmp != null)
                        DrawMethodDropdown(cmp, actMethodProp, "方法", GetVoidNoParamMethods);

                    EditorGUILayout.EndVertical();
                }

                if (GUILayout.Button("+ 方法"))
                    actionsProp.arraySize++;

                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("+ 添加关键词动作"))
                _keywordActions.arraySize++;

            EditorGUILayout.HelpBox("Contains = 包含关键词即触发。Hide = 关键词从UI隐藏。", MessageType.Info);
        }

        #endregion

        #region Shared Helpers

        private void DrawMethodDropdown(MonoBehaviour component, SerializedProperty methodNameProp, string label, Func<MonoBehaviour, List<string>> filter)
        {
            var methods = filter(component);

            if (methods.Count > 0)
            {
                int idx = methods.IndexOf(methodNameProp.stringValue);
                if (idx < 0) idx = 0;
                idx = EditorGUILayout.Popup(label, idx, methods.ToArray());
                methodNameProp.stringValue = methods[idx];
            }
            else
                EditorGUILayout.HelpBox("该组件没有可用方法", MessageType.Warning);
        }

        private List<string> GetAllPublicMethods(MonoBehaviour c)
        {
            var list = new List<string>();
            foreach (var m in c.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName) continue;
                if (m.DeclaringType == typeof(MonoBehaviour) || m.DeclaringType == typeof(Behaviour) ||
                    m.DeclaringType == typeof(Component) || m.DeclaringType == typeof(UnityEngine.Object))
                    continue;
                list.Add(m.Name);
            }
            return list;
        }

        private List<string> GetReturnBoolOrTupleMethods(MonoBehaviour c)
        {
            var list = new List<string>();
            foreach (var m in c.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName) continue;
                if (m.GetParameters().Length > 0) continue;
                if (m.DeclaringType == typeof(MonoBehaviour) || m.DeclaringType == typeof(Behaviour) ||
                    m.DeclaringType == typeof(Component) || m.DeclaringType == typeof(UnityEngine.Object))
                    continue;
                if (m.ReturnType == typeof(bool) ||
                    m.ReturnType == typeof(ValueTuple<bool, string>) ||
                    m.ReturnType == typeof(Tuple<bool, string>))
                    list.Add(m.Name);
            }
            return list;
        }

        private List<string> GetReturnStringMethods(MonoBehaviour c)
        {
            var list = new List<string>();
            foreach (var m in c.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName) continue;
                if (m.ReturnType != typeof(string)) continue;
                if (m.GetParameters().Length > 0) continue;
                if (m.DeclaringType == typeof(MonoBehaviour) || m.DeclaringType == typeof(Behaviour) ||
                    m.DeclaringType == typeof(Component) || m.DeclaringType == typeof(UnityEngine.Object))
                    continue;
                list.Add(m.Name);
            }
            return list;
        }

        private List<string> GetVoidStreamChunkMethods(MonoBehaviour c)
        {
            var list = new List<string>();
            foreach (var m in c.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName) continue;
                if (m.ReturnType != typeof(void)) continue;
                var ps = m.GetParameters();
                if (ps.Length != 1 || ps[0].ParameterType != typeof(StreamChunk)) continue;
                if (m.DeclaringType == typeof(MonoBehaviour) || m.DeclaringType == typeof(Behaviour) ||
                    m.DeclaringType == typeof(Component) || m.DeclaringType == typeof(UnityEngine.Object))
                    continue;
                list.Add(m.Name);
            }
            return list;
        }

        private List<string> GetVoidNoParamMethods(MonoBehaviour c)
        {
            var list = new List<string>();
            foreach (var m in c.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (m.IsSpecialName) continue;
                if (m.ReturnType != typeof(void)) continue;
                if (m.GetParameters().Length > 0) continue;
                if (m.DeclaringType == typeof(MonoBehaviour) || m.DeclaringType == typeof(Behaviour) ||
                    m.DeclaringType == typeof(Component) || m.DeclaringType == typeof(UnityEngine.Object))
                    continue;
                list.Add(m.Name);
            }
            return list;
        }

        private string MapTypeName(Type t)
        {
            if (t == typeof(string)) return "string";
            if (t == typeof(int)) return "int";
            if (t == typeof(float)) return "float";
            if (t == typeof(bool)) return "bool";
            if (t == typeof(double)) return "double";
            if (t == typeof(long)) return "long";
            if (t == typeof(Vector3)) return "Vector3";
            if (t == typeof(Vector2)) return "Vector2";
            return t.Name;
        }

        #endregion

        #region Create Prompt Template

        [MenuItem("Assets/Create/Tina/Prompt Template", false, 82)]
        private static void CreatePromptTemplate()
        {
            string selectedPath = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(selectedPath))
                selectedPath = "Assets";
            else if (!AssetDatabase.IsValidFolder(selectedPath))
                selectedPath = Path.GetDirectoryName(selectedPath);

            string path = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(selectedPath, "NewTinaPrompt.md"));
            string template = @"<role>在这里填充你的角色信息</role>
<Sample_dialogue>在这里添加你的对话示例</Sample_dialogue>
<rule>
1. 你运行在游戏引擎里，情绪和动作表达由开发者通过关键词系统控制，**严禁使用任何括号包裹文字来表达情绪或动作**（包括但不限于'（内容）'、'【内容】'、'[内容]'），你必须直接自然地说话，不要额外添加任何括号描述；
2. 当角色设定里面没有提到的，请不要虚构事实，诚实地回答自己不清楚；
3. 话语尽可能贴近现实，保持简短，不要长篇大论；
4. 当开发者定义了关键词行为时，引擎会自动匹配并触发对应的行为。
</rule>
<environment>
{{ENVIRONMENT}}
</environment>

<scene_objects>
{{SCENE_OBJECTS}}
</scene_objects>

<timeline>
{{TIMELINE}}
</timeline>

<keyword_actions>
{{KEYWORD_ACTIONS}}
</keyword_actions>

<tools>
{{TOOLS}}
</tools>
";
            File.WriteAllText(path, template, System.Text.Encoding.UTF8);
            AssetDatabase.Refresh();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        [MenuItem("Assets/Create/Tina/Prompt Template", true)]
        private static bool ValidateCreatePromptTemplate()
        {
            return true;
        }

        #endregion
    }
}
#endif