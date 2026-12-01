// ============================================================================
//  AutoSellContainer  v3.1.0  ——  SPT 4.1.6 / EFT 0.16.9.40743 / BepInEx 5.4.23.5
// ----------------------------------------------------------------------------
//  功能
//    1) 批量上架    Alt+S  ：商人界面，悬停背包/弹挂 → 全部物品摆上交易桌
//    2) 快捷卸弹匣  Alt+X  ：悬停弹匣 → 卸空其中子弹（局内/局外通用）
//
//  设计说明
//    SPT 4.1.6 的 Assembly-CSharp.dll 是编译产物（无源码），且相比 3.7.1 大量类型
//    改名（LootItemClass→CompoundItem、GClass2623→ItemContext、Grids→Containers，
//    并新增 *OperationDescriptor 物品操作体系）。因此本文件对游戏 API 的访问全部
//    走运行时反射（HarmonyLib.AccessTools），只对 BepInEx / SPT.Reflection / Unity
//    这些稳定接口做编译期引用 —— 这样即使游戏侧再微调签名，插件也不会编译失败。
//
//    若某项功能在游戏内未生效，请把 BepInEx\LogOutput.log 发给作者：启动时会自动
//    把用到的游戏 API 成员清单写进日志（Diagnostics.DumpApiOnStartup）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SPT.Reflection.Patching;
using UnityEngine;

namespace AutoSellContainer
{
    // ========================================================================
    // 1. 插件入口
    // ========================================================================
    [BepInPlugin("com.custom.autosellcontainer", "AutoSellContainer", "3.1.0")]
    [BepInDependency("com.SPT.core")]
    public class AutoSellPlugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;

        public static ConfigEntry<KeyboardShortcut> KeySell;
        public static ConfigEntry<KeyboardShortcut> KeyUnload;
        public static ConfigEntry<bool> DumpApi;

        private void Awake()
        {
            Log = Logger;

            KeySell = Config.Bind("Hotkeys", "Sell",
                new KeyboardShortcut(KeyCode.S, KeyCode.LeftAlt),
                "批量上架：商人界面，悬停背包/弹挂后按下，把其中全部物品摆上交易桌");
            KeyUnload = Config.Bind("Hotkeys", "Unload",
                new KeyboardShortcut(KeyCode.X, KeyCode.LeftAlt),
                "快捷卸弹匣：悬停弹匣后按下，卸空其中子弹");
            DumpApi = Config.Bind("Diagnostics", "DumpApiOnStartup", true,
                "启动时把用到的游戏 API 成员写入 BepInEx 日志（排查问题用）");

            SafeEnable(new TradingTableShowPatch());
            SafeEnable(new TradingTableClosePatch());

            gameObject.AddComponent<AutoSellHotkey>();

            Log.LogInfo(string.Format(
                "[AutoSell] v3.1.0 loaded. Sell={0} | Unload={1}",
                KeySell.Value, KeyUnload.Value));

            if (DumpApi.Value) ApiDump.LogAll();
        }

        private static void SafeEnable(ModulePatch patch)
        {
            try
            {
                patch.Enable();
            }
            catch (Exception ex)
            {
                Log.LogError("[AutoSell] patch enable failed: " + ex.Message);
            }
        }
    }

    // ========================================================================
    // 2. 反射工具
    // ========================================================================
    internal static class Api
    {
        private const BindingFlags All =
            BindingFlags.Public | BindingFlags.NonPublic |
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        public static Type Type(string fullName)
        {
            try { return AccessTools.TypeByName(fullName); }
            catch { return null; }
        }

        public static PropertyInfo Prop(Type t, string name)
        {
            Type cur = t;
            while (cur != null && cur != typeof(object))
            {
                PropertyInfo p = cur.GetProperty(name, All);
                if (p != null) return p;
                cur = cur.BaseType;
            }
            return null;
        }

        public static FieldInfo Field(Type t, string name)
        {
            Type cur = t;
            while (cur != null && cur != typeof(object))
            {
                FieldInfo f = cur.GetField(name, All);
                if (f != null) return f;
                cur = cur.BaseType;
            }
            return null;
        }

        public static MethodInfo Method(Type t, string name, int paramCount)
        {
            Type cur = t;
            while (cur != null && cur != typeof(object))
            {
                MethodInfo[] ms = cur.GetMethods(All);
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i].Name == name && ms[i].GetParameters().Length == paramCount)
                        return ms[i];
                }
                cur = cur.BaseType;
            }
            return null;
        }

        public static MethodInfo MethodAny(Type t, string name)
        {
            Type cur = t;
            while (cur != null && cur != typeof(object))
            {
                MethodInfo[] ms = cur.GetMethods(All);
                for (int i = 0; i < ms.Length; i++)
                    if (ms[i].Name == name) return ms[i];
                cur = cur.BaseType;
            }
            return null;
        }

        public static bool HasMethod(Type t, string name)
        {
            return MethodAny(t, name) != null;
        }

        public static object GetMember(object target, string name)
        {
            if (target == null) return null;
            Type t = target.GetType();

            PropertyInfo p = Prop(t, name);
            if (p != null && p.CanRead && p.GetIndexParameters().Length == 0)
            {
                try { return p.GetValue(target, null); }
                catch { }
            }

            FieldInfo f = Field(t, name);
            if (f != null)
            {
                try { return f.GetValue(target); }
                catch { }
            }
            return null;
        }

        public static object StaticMember(Type t, string name)
        {
            if (t == null) return null;
            PropertyInfo p = t.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (p != null) { try { return p.GetValue(null, null); } catch { } }
            FieldInfo f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (f != null) { try { return f.GetValue(null); } catch { } }
            return null;
        }

        public static object DefaultValue(Type t)
        {
            if (t == null) return null;
            if (t.IsValueType && Nullable.GetUnderlyingType(t) == null)
                return Activator.CreateInstance(t);
            return null;
        }

        public static bool IsTypeName(object o, string typeName)
        {
            if (o == null) return false;
            Type t = o.GetType();
            while (t != null && t != typeof(object))
            {
                if (t.Name == typeName) return true;
                t = t.BaseType;
            }
            return false;
        }

        public static string DescribeType(Type t)
        {
            if (t == null) return "<null>";
            return t.FullName ?? t.Name;
        }
    }

    // ========================================================================
    // 3. 运行状态
    // ========================================================================
    internal static class AutoSellState
    {
        /// <summary>商人交易控制器（含 CanPrepareItemToSell / QuickFindTradingAppropriatePlace）</summary>
        public static object Controller;
        public static bool Busy;
    }

    // ========================================================================
    // 4. 通知
    // ========================================================================
    internal static class Notify
    {
        private static bool _resolved;
        private static MethodInfo _method;
        private static object _instance;

        public static void Show(string text)
        {
            AutoSellPlugin.Log.LogInfo("[AutoSell] " + text);
            try
            {
                Resolve();
                if (_method == null) return;

                ParameterInfo[] ps = _method.GetParameters();
                object[] args = new object[ps.Length];
                args[0] = text;
                for (int i = 1; i < ps.Length; i++) args[i] = Fallback(ps[i].ParameterType);

                object target = _method.IsStatic ? null : _instance;
                if (!_method.IsStatic && target == null) return;

                _method.Invoke(target, args);
            }
            catch (Exception ex)
            {
                AutoSellPlugin.Log.LogError("[AutoSell] notify failed: " + ex.Message);
            }
        }

        private static object Fallback(Type t)
        {
            if (t == null || !t.IsEnum) return Api.DefaultValue(t);
            object first = null;
            foreach (object v in Enum.GetValues(t))
            {
                if (first == null) first = v;
                if (string.Equals(v.ToString(), "Long", StringComparison.OrdinalIgnoreCase)) return v;
            }
            return first;
        }

        private static void Resolve()
        {
            if (_resolved) return;
            _resolved = true;

            string[] hosts = { "EFT.Communications.NotificationManager", "EFT.Communications.Notifications" };
            for (int h = 0; h < hosts.Length; h++)
            {
                Type t = Api.Type(hosts[h]);
                if (t == null) continue;

                MethodInfo m = Api.Method(t, "DisplayMessageNotification", 2)
                            ?? Api.Method(t, "DisplayMessageNotification", 1);
                if (m == null) continue;

                if (!m.IsStatic)
                {
                    object inst = Api.StaticMember(t, "Instance") ?? SingletonInstance(t);
                    if (inst == null) continue;
                    _instance = inst;
                }

                _method = m;
                AutoSellPlugin.Log.LogInfo("[AutoSell] notify -> " + t.FullName + "." + m.Name +
                                           (m.IsStatic ? " (static)" : " (instance)"));
                return;
            }

            AutoSellPlugin.Log.LogWarning("[AutoSell] NotificationManager 未解析成功，将只写日志");
        }

        private static object SingletonInstance(Type t)
        {
            Type sg = Api.Type("Comfort.Common.Singleton`1");
            if (sg == null) return null;
            try
            {
                Type closed = sg.MakeGenericType(t);
                return Api.StaticMember(closed, "Instance");
            }
            catch { return null; }
        }
    }

    // ========================================================================
    // 5. 悬停探测
    // ========================================================================
    internal static class Hover
    {
        public static object UiContext()
        {
            Type t = Api.Type("EFT.UI.ItemUiContext");
            return t == null ? null : Api.StaticMember(t, "Instance");
        }

        public static bool IsContextType(object ui, string name)
        {
            object v = Api.GetMember(ui, "ContextType");
            return v != null && string.Equals(v.ToString(), name, StringComparison.Ordinal);
        }

        public static object ItemContext(object ui)
        {
            if (ui == null) return null;
            return Api.GetMember(ui, "CurrentItemContext")
                ?? Api.GetMember(ui, "_currentItemContext")
                ?? Api.GetMember(ui, "CurrentTargetItemContext")
                ?? Api.GetMember(ui, "_currentTargetItemContext");
        }

        public static object Item(object ui)
        {
            object ctx = ItemContext(ui);
            return ctx == null ? null : Api.GetMember(ctx, "Item");
        }
    }

    // ========================================================================
    // 6. 物品遍历
    // ========================================================================
    internal static class ItemCollector
    {
        private static string IdOf(object item)
        {
            object v = Api.GetMember(item, "Id");
            return v == null ? null : v.ToString();
        }

        public static List<object> Containers(object item)
        {
            var list = new List<object>();
            if (item == null) return list;
            IEnumerable e = Api.GetMember(item, "Containers") as IEnumerable;
            if (e == null) return list;
            foreach (object o in e) if (o != null) list.Add(o);
            return list;
        }

        public static List<object> Items(object container)
        {
            var list = new List<object>();
            if (container == null) return list;
            IEnumerable e = Api.GetMember(container, "Items") as IEnumerable;
            if (e == null) return list;
            foreach (object o in e) if (o != null) list.Add(o);
            return list;
        }

        /// <summary>是否为「容器」：拥有至少一个格子</summary>
        public static bool IsContainer(object item)
        {
            return Containers(item).Count > 0;
        }

        /// <summary>容器内是否有东西</summary>
        public static bool HasContent(object item)
        {
            foreach (object c in Containers(item))
                if (Items(c).Count > 0) return true;
            return false;
        }

        /// <summary>待上架物品：递归取叶子，跳过有内容的子容器</summary>
        public static List<object> CollectLeaves(object root)
        {
            var result = new List<object>();
            var seen = new HashSet<string>();
            var stack = new Stack<object>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                object cur = stack.Pop();
                foreach (object c in Containers(cur))
                {
                    foreach (object child in Items(c))
                    {
                        if (child == null) continue;

                        if (HasContent(child))
                        {
                            stack.Push(child);
                            continue;
                        }

                        string id = IdOf(child);
                        if (id == null || seen.Add(id)) result.Add(child);
                    }
                }
            }
            return result;
        }
    }

    // ========================================================================
    // 7. 交易桥（批量上架）
    // ========================================================================
    internal static class TraderBridge
    {
        public static bool CanPrepare(object controller, object item)
        {
            if (controller == null || item == null) return false;
            MethodInfo m = Api.Method(controller.GetType(), "CanPrepareItemToSell", 1);
            if (m == null) return false;
            try { return (bool)m.Invoke(controller, new object[] { item }); }
            catch { return false; }
        }

        public static bool Place(object controller, object item)
        {
            if (controller == null || item == null) return false;

            MethodInfo m = Api.Method(controller.GetType(), "QuickFindTradingAppropriatePlace", 2)
                        ?? Api.Method(controller.GetType(), "QuickFindTradingAppropriatePlace", 1);
            if (m == null) return false;

            try
            {
                ParameterInfo[] ps = m.GetParameters();
                object[] args = new object[ps.Length];
                args[0] = item;
                for (int i = 1; i < ps.Length; i++) args[i] = Api.DefaultValue(ps[i].ParameterType);

                object r = m.Invoke(controller, args);
                if (r == null) return false;
                if (r is bool) return (bool)r;
                return true;
            }
            catch { return false; }
        }
    }

    // ========================================================================
    // 8. 原生交互桥（卸弹匣）
    // ========================================================================
    internal static class NativeOps
    {
        /// <summary>尝试执行游戏原生的「卸下弹匣内子弹」交互</summary>
        public static bool TryUnloadMagazine(object uiContext, object itemContext, object magazine)
        {
            const string wantMethod = "UnloadAmmo";
            const string wantNested = "CG_UnloadAmmo";

            string[] hosts = { "EFT.UI.ItemUiContext", "EFT.UI.BaseItemContextInteractions" };

            for (int h = 0; h < hosts.Length; h++)
            {
                Type ht = Api.Type(hosts[h]);
                if (ht == null) continue;

                // 策略 A：编译器生成的交互类（CG_UnloadAmmo）—— 实例化后调用其执行方法
                Type nt = ht.GetNestedType(wantNested, BindingFlags.Public | BindingFlags.NonPublic);
                if (nt != null)
                {
                    AutoSellPlugin.Log.LogInfo("[AutoSell] native interaction found: " + nt.FullName);
                    ApiDump.LogType(nt, "    ");
                    if (Activate(nt, uiContext, itemContext, magazine)) return true;
                }

                // 策略 B：宿主类型上直接同名的方法
                MethodInfo m = Api.MethodAny(ht, wantMethod);
                if (m != null)
                {
                    AutoSellPlugin.Log.LogInfo("[AutoSell] native method found: " +
                                               Api.DescribeType(m.DeclaringType) + "." + m.Name);
                    if (Call(m, uiContext, itemContext, magazine)) return true;
                }
            }

            AutoSellPlugin.Log.LogWarning("[AutoSell] 未找到卸弹匣的原生调用路径，请把日志发给作者" +
                                          "（上方已输出候选类型成员）");
            return false;
        }

        private static bool Activate(Type t, object ui, object ctx, object item)
        {
            ConstructorInfo[] ctors = t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < ctors.Length; i++)
            {
                object[] args = BuildArgs(ctors[i].GetParameters(), ui, ctx, item);
                if (args == null) continue;

                object inst;
                try { inst = ctors[i].Invoke(args); }
                catch (Exception ex)
                {
                    AutoSellPlugin.Log.LogWarning("[AutoSell] ctor " + t.Name + " 失败: " + ex.Message);
                    continue;
                }

                MethodInfo run = FindRunner(t);
                if (run == null)
                {
                    AutoSellPlugin.Log.LogWarning("[AutoSell] " + t.Name + " 无可用执行方法");
                    return false;
                }

                object[] rargs = BuildArgs(run.GetParameters(), ui, ctx, item);
                if (rargs == null) continue;

                try
                {
                    run.Invoke(inst, rargs);
                    return true;
                }
                catch (Exception ex)
                {
                    AutoSellPlugin.Log.LogWarning("[AutoSell] run " + t.Name + "." + run.Name + " 失败: " + ex.Message);
                }
            }
            return false;
        }

        private static bool Call(MethodInfo m, object ui, object ctx, object item)
        {
            object[] args = BuildArgs(m.GetParameters(), ui, ctx, item);
            if (args == null) return false;
            try
            {
                m.Invoke(m.IsStatic ? null : ui, args);
                return true;
            }
            catch (Exception ex)
            {
                AutoSellPlugin.Log.LogWarning("[AutoSell] invoke " + m.Name + " 失败: " + ex.Message);
                return false;
            }
        }

        private static MethodInfo FindRunner(Type t)
        {
            string[] names = { "Run", "Execute", "Activate", "Invoke", "TryRun", "Perform" };
            for (int i = 0; i < names.Length; i++)
            {
                MethodInfo m = Api.Method(t, names[i], 0);
                if (m != null) return m;
            }
            MethodInfo[] ms = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                           BindingFlags.Instance | BindingFlags.DeclaredOnly);
            for (int i = 0; i < ms.Length; i++)
                if (!ms[i].IsSpecialName && ms[i].GetParameters().Length == 0) return ms[i];
            return null;
        }

        private static object[] BuildArgs(ParameterInfo[] ps, object ui, object ctx, object item)
        {
            object[] args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                Type pt = ps[i].ParameterType;
                if (ctx != null && pt.IsInstanceOfType(ctx)) { args[i] = ctx; continue; }
                if (item != null && pt.IsInstanceOfType(item)) { args[i] = item; continue; }
                if (ui != null && pt.IsInstanceOfType(ui)) { args[i] = ui; continue; }
                if (pt.IsValueType && Nullable.GetUnderlyingType(pt) == null)
                {
                    args[i] = Activator.CreateInstance(pt);
                    continue;
                }
                args[i] = null;
            }
            return args;
        }
    }

    // ========================================================================
    // 9. API 诊断输出
    // ========================================================================
    internal static class ApiDump
    {
        private static readonly string[] Targets =
        {
            "EFT.UI.ItemUiContext",
            "EFT.UI.TradingTable",
            "EFT.UI.TraderDealScreen",
            "EFT.UI.ContextInteractions`1",
            "EFT.UI.BaseItemContextInteractions",
            "EFT.UI.InteractionAction",
            "EFT.InventoryLogic.ItemContext",
            "EFT.InventoryLogic.CompoundItem",
            "EFT.InventoryLogic.Magazine",
            "EFT.Communications.NotificationManager",
        };

        public static void LogAll()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[AutoSell] ===== API dump begin =====");

            for (int i = 0; i < Targets.Length; i++)
            {
                Type t = Api.Type(Targets[i]);
                sb.AppendLine("[AutoSell] --- " + Targets[i] + " -> " + (t == null ? "NOT FOUND" : "ok"));
                if (t != null) AppendType(t, sb, "    ");
            }

            sb.AppendLine("[AutoSell] ===== API dump end =====");
            AutoSellPlugin.Log.LogInfo(sb.ToString());
        }

        public static void LogType(Type t, string indent)
        {
            if (t == null) return;
            var sb = new StringBuilder();
            AppendType(t, sb, indent);
            AutoSellPlugin.Log.LogInfo(sb.ToString());
        }

        private static void AppendType(Type t, StringBuilder sb, string indent)
        {
            sb.AppendLine(indent + "type " + Api.DescribeType(t) + " : " + Api.DescribeType(t.BaseType));

            ConstructorInfo[] ctors = t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            for (int i = 0; i < ctors.Length; i++)
                sb.AppendLine(indent + "  ctor " + Signature(ctors[i].GetParameters()));

            MethodInfo[] ms = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                           BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            for (int i = 0; i < ms.Length; i++)
                sb.AppendLine(indent + "  method " + Api.DescribeType(ms[i].ReturnType) + " " +
                              ms[i].Name + Signature(ms[i].GetParameters()));

            Type[] nested = t.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < nested.Length; i++)
            {
                sb.AppendLine(indent + "  nested " + nested[i].Name);
                if (nested[i].Name.StartsWith("CG_", StringComparison.Ordinal))
                    AppendType(nested[i], sb, indent + "    ");
            }
        }

        private static string Signature(ParameterInfo[] ps)
        {
            var sb = new StringBuilder("(");
            for (int i = 0; i < ps.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(Api.DescribeType(ps[i].ParameterType));
                sb.Append(' ');
                sb.Append(ps[i].Name);
            }
            sb.Append(')');
            return sb.ToString();
        }
    }

    // ========================================================================
    // 10. Harmony 补丁
    // ========================================================================
    public class TradingTableShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            Type t = Api.Type("EFT.UI.TradingTable");
            if (t == null) return null;
            return Api.Method(t, "Show", 1) ?? Api.Method(t, "Show", 2) ?? Api.MethodAny(t, "Show");
        }

        [PatchPostfix]
        public static void Postfix(object[] __args)
        {
            try
            {
                if (__args == null) return;
                for (int i = 0; i < __args.Length; i++)
                {
                    object a = __args[i];
                    if (a == null) continue;
                    if (Api.HasMethod(a.GetType(), "QuickFindTradingAppropriatePlace"))
                    {
                        AutoSellState.Controller = a;
                        AutoSellPlugin.Log.LogInfo("[AutoSell] trader controller captured: " + Api.DescribeType(a.GetType()));
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                AutoSellPlugin.Log.LogError("[AutoSell] show patch: " + ex.Message);
            }
        }
    }

    public class TradingTableClosePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            Type t = Api.Type("EFT.UI.TradingTable");
            if (t == null) return null;
            return Api.Method(t, "Close", 0) ?? Api.MethodAny(t, "Close");
        }

        [PatchPostfix]
        public static void Postfix()
        {
            AutoSellState.Controller = null;
        }
    }

    // ========================================================================
    // 11. 热键
    // ========================================================================
    public class AutoSellHotkey : MonoBehaviour
    {
        public static AutoSellHotkey Instance;

        private void Awake()
        {
            Instance = this;
        }

        private static bool Down(ConfigEntry<KeyboardShortcut> entry)
        {
            if (entry == null) return false;
            KeyboardShortcut sc = entry.Value;
            if (!Input.GetKeyDown(sc.MainKey)) return false;
            foreach (KeyCode m in sc.Modifiers)
                if (!Input.GetKey(m)) return false;
            return true;
        }

        private void Update()
        {
            if (Down(AutoSellPlugin.KeySell))
            {
                DoSell();
                return;
            }
            if (Down(AutoSellPlugin.KeyUnload))
            {
                DoUnload();
            }
        }

        // ---------------- 批量上架 ----------------
        private void DoSell()
        {
            object ui = Hover.UiContext();
            if (ui == null) { Notify.Show("[AutoSell] 界面未就绪"); return; }

            if (!Hover.IsContextType(ui, "TraderScreen"))
            {
                Notify.Show("[AutoSell] 请先打开商人交易界面");
                return;
            }

            if (AutoSellState.Controller == null)
            {
                Notify.Show("[AutoSell] 未捕获到交易控制器，请关闭并重新打开交易界面");
                return;
            }

            object item = Hover.Item(ui);
            if (item == null || !ItemCollector.IsContainer(item))
            {
                Notify.Show("[AutoSell] 请把鼠标悬停在背包 / 弹挂上再按热键");
                return;
            }

            List<object> items = ItemCollector.CollectLeaves(item);
            if (items.Count == 0)
            {
                Notify.Show("[AutoSell] 该容器是空的");
                return;
            }

            StartCoroutine(SellRoutine(items));
        }

        private IEnumerator SellRoutine(List<object> items)
        {
            if (AutoSellState.Busy) yield break;
            AutoSellState.Busy = true;

            const int FailStreakLimit = 5;
            const int ItemsPerFrame = 25;

            int placed = 0, skipped = 0, failStreak = 0;
            Notify.Show(string.Format("[AutoSell] 开始装填，共 {0} 件...", items.Count));

            for (int i = 0; i < items.Count; i++)
            {
                object item = items[i];
                if (item == null) continue;

                bool ok = false, sellable = false;
                try
                {
                    sellable = TraderBridge.CanPrepare(AutoSellState.Controller, item);
                    if (sellable) ok = TraderBridge.Place(AutoSellState.Controller, item);
                }
                catch (Exception ex)
                {
                    AutoSellPlugin.Log.LogError("[AutoSell] place failed: " + ex.Message);
                }

                if (ok) { placed++; failStreak = 0; }
                else
                {
                    if (sellable)
                    {
                        failStreak++;
                        if (failStreak >= FailStreakLimit)
                        {
                            Notify.Show(string.Format(
                                "[AutoSell] 交易桌已满，已装填 {0} 件。\n请点击 DEAL 成交后再按一次热键继续。", placed));
                            break;
                        }
                    }
                    skipped++;
                }

                if ((i + 1) % ItemsPerFrame == 0) yield return null;
            }

            AutoSellState.Busy = false;
            Notify.Show(string.Format("[AutoSell] 装填完成：上架 {0} 件，跳过 {1} 件。\n请核对价格后点击 DEAL。", placed, skipped));
        }

        // ---------------- 快捷卸弹匣 ----------------
        private void DoUnload()
        {
            object ui = Hover.UiContext();
            if (ui == null) return;

            object item = Hover.Item(ui);
            if (item == null || !Api.IsTypeName(item, "Magazine"))
            {
                Notify.Show("[AutoSell] 请把鼠标悬停在一个弹匣上");
                return;
            }

            object ctx = Hover.ItemContext(ui);
            bool ok = NativeOps.TryUnloadMagazine(ui, ctx, item);
            Notify.Show(ok ? "[AutoSell] 已卸空该弹匣" : "[AutoSell] 卸弹匣失败，详见日志");
        }
    }
}
