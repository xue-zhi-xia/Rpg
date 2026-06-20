# TinaSceneRegistry

场景物件全局注册表，单例组件（DontDestroyOnLoad）。

## 职责

- 所有 `TinaSceneObject` 的自动注册/注销（Awake/OnDestroy）
- 按 ObjectId 查找物件（FindById）
- interact_with_object 工具定义 + 执行
- 编辑器窗口支持（Window > Tina > Scene Object Registry）

## 工具注册

`TinaAgent.RefreshTools()` 会调用 `reg.GetInteractTool()` 注册 `interact_with_object`。

## 使用

```csharp
var reg = TinaSceneRegistry.Instance;
var obj = reg.FindById("MainScene_Door_01");

// 执行交互
string result = reg.ExecuteInteract("MainScene_Door_01", "open", agent.transform);

// 获取所有物件
var all = reg.GetAllObjects();
```

## 生命周期

- 场景加载时扫描已存在的 TinaSceneObject
- 跨场景保留（DontDestroyOnLoad）
- 场景切换时旧物件自动注销，新物件自动注册