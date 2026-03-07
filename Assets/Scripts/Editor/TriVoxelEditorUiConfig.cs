using UnityEditor;
using TriVoxel.Runtime;

namespace TriVoxel.Editor
{
    static class TriVoxelEditorUiConfig
    {
        public enum HubLanguage
        {
            English = 0,
            Chinese = 1,
        }

        const string LanguageSessionKey = "TriVoxelEditorHub.Language";

        public static HubLanguage CurrentLanguage
        {
            get => (HubLanguage)SessionState.GetInt(LanguageSessionKey, 0);
            set => SessionState.SetInt(LanguageSessionKey, (int)value);
        }

        public static string Text(string english, string chinese)
        {
            return CurrentLanguage == HubLanguage.Chinese ? chinese : english;
        }

        public static string[] HubPageNames => new[]
        {
            Text("Config", "\u914d\u7f6e"),
            Text("Terrain", "\u5730\u5f62"),
            Text("Rules", "\u89c4\u5219"),
            Text("Presentation", "\u8868\u73b0"),
            Text("Level", "\u5173\u5361"),
        };

        public static string[] SceneEditSectionNames => new[]
        {
            Text("Contour", "\u8f6e\u5ed3"),
            Text("Material Brush", "\u6750\u8d28\u753b\u7b14"),
            Text("Palette", "\u8c03\u8272\u677f"),
        };

        public static string HubTitle => Text("TriVoxel Editor Hub", "TriVoxel \u7f16\u8f91\u5de5\u4f5c\u53f0");

        public static string HubSubtitle => Text(
            "A unified entry point for terrain authoring, rules, presentation, and level assembly.",
            "\u7edf\u4e00\u7684\u5165\u53e3\uff1a\u7528\u4e8e\u5730\u5f62\u7f16\u8f91\u3001\u89c4\u5219\u914d\u7f6e\u3001\u8868\u73b0\u914d\u7f6e\u4e0e\u5173\u5361\u88c5\u914d\u3002");

        public static string SceneEditToolTitle => Text("Tri Terrain Edit Tool", "\u5730\u5f62\u7f16\u8f91\u5de5\u5177");

        public static string OperationGuide => Text(
            "Recommended workflow:\n1. Use Terrain > Create New TriGround to create a terrain.\n2. Assign Image Source, adjust Image Import Settings, then Generate Terrain From Current Image if needed.\n3. Use Open Scene Edit Tool for point editing, brush painting, and palette work.\n4. Use Publish Terrain to save or publish into the selected batch.\n5. Use Rules / Presentation / Level pages only when you need system-level changes.",
            "\u63a8\u8350\u6d41\u7a0b\uff1a\n1. \u5728 Terrain \u4e2d\u4f7f\u7528 Create New TriGround \u521b\u5efa\u5730\u5f62\u3002\n2. \u5982\u9700\u8d34\u56fe\u5bfc\u5165\uff0c\u5148\u8bbe\u7f6e Image Source\uff0c\u518d\u8c03\u6574 Image Import Settings\uff0c\u6700\u540e\u6267\u884c Generate Terrain From Current Image\u3002\n3. \u9700\u8981\u7f16\u8f91\u70b9\u3001\u5237\u6750\u8d28\u3001\u8c03\u6574\u8c03\u8272\u677f\u65f6\uff0c\u4f7f\u7528 Open Scene Edit Tool\u3002\n4. \u5b8c\u6210\u540e\u7528 Publish Terrain \u4fdd\u5b58\u6216\u53d1\u5e03\u5230\u5f53\u524d\u6279\u6b21\u3002\n5. \u53ea\u6709\u5728\u9700\u8981\u7cfb\u7edf\u7ea7\u8c03\u6574\u65f6\uff0c\u518d\u8fdb\u5165 Rules / Presentation / Level \u9875\u9762\u3002");
    }
}