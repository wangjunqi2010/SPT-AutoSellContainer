using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;

namespace ApiDump
{
    internal static class Program
    {
        private const string DefaultGameAsm =
            "/mnt/e/GAME/EFT/EscapeFromTarkov_Data/Managed/Assembly-CSharp.dll";
        private const string DefaultOut =
            "/mnt/e/CODE/MOD/AutoSellContainer/api_dump.txt";

        private static readonly string[] Targets =
        {
            "EFT.UI.ItemUiContext",
            "EFT.UI.TradingTable",
            "EFT.UI.TraderDealScreen",
            "EFT.UI.ContextInteractions",
            "EFT.UI.BaseContextInteractions",
            "EFT.UI.BaseItemContextInteractions",
            "EFT.UI.InteractionAction",
            "EFT.UI.DynamicContextInteraction",
            "EFT.UI.SpecifiedContextButtons",
            "EFT.InventoryLogic.ItemContext",
            "EFT.InventoryLogic.CompoundItem",
            "EFT.InventoryLogic.Magazine",
            "EFT.InventoryLogic.AmmoBox",
            "EFT.InventoryLogic.AmmoPack",
            "EFT.InventoryLogic.Ammo",
            "EFT.InventoryLogic.InventoryController",
            "EFT.InventoryLogic.Item",
            "EFT.Communications.NotificationManager",
            "EFT.Trading.TraderController",
            "EFT.Trading.Trader",
            "EFT.Trading.Assortment",
            "UnloadMagOperationDescriptor",
            "EItemUiContextType",
            "EItemInfoButton",
        };

        private static int Main(string[] args)
        {
            string asmPath = args.Length > 0 ? args[0] : DefaultGameAsm;
            string outPath = args.Length > 1 ? args[1] : DefaultOut;

            var sb = new StringBuilder();
            sb.AppendLine("# AutoSellContainer :: API dump for SPT 4.1.6");
            sb.AppendLine("# assembly : " + asmPath);
            sb.AppendLine("# generated: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine();

            if (!File.Exists(asmPath))
            {
                sb.AppendLine("!! assembly not found: " + asmPath);
                File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
                Console.Error.WriteLine("assembly not found: " + asmPath);
                return 2;
            }

            try
            {
                DumpAssembly(asmPath, sb, Targets);
            }
            catch (Exception ex)
            {
                sb.AppendLine("!! dump failed: " + ex);
            }

            string reflection = "/mnt/e/GAME/EFT/BepInEx/plugins/spt/spt-reflection.dll";
            if (File.Exists(reflection))
            {
                try { DumpAssembly(reflection, sb, new[] { "ModulePatch" }); }
                catch (Exception ex) { sb.AppendLine("!! reflection dump failed: " + ex); }
            }

            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            Console.WriteLine("written -> " + outPath);
            Console.WriteLine("lines   -> " + sb.ToString().Split('\n').Length);
            return 0;
        }

        private static void DumpAssembly(string path, StringBuilder sb, string[] targets)
        {
            var asm = AssemblyDefinition.ReadAssembly(path, new ReaderParameters { ReadSymbols = false });

            sb.AppendLine("============================================================");
            sb.AppendLine("ASSEMBLY " + asm.Name.Name + " v" + asm.Name.Version);
            sb.AppendLine("refs: " + string.Join(", ", asm.MainModule.AssemblyReferences.Select(r => r.Name)));
            sb.AppendLine("============================================================");

            var all = new List<TypeDefinition>();
            foreach (var t in asm.MainModule.Types) Collect(t, all);

            foreach (string target in targets)
            {
                var hits = all.Where(t => t.FullName.Contains(target)).ToList();
                sb.AppendLine();
                sb.AppendLine("---------- TARGET: " + target + "  (" + hits.Count + " hit) ----------");
                foreach (var hit in hits) DumpType(hit, sb, "");
            }
        }

        private static void Collect(TypeDefinition t, List<TypeDefinition> list)
        {
            list.Add(t);
            foreach (var n in t.NestedTypes) Collect(n, list);
        }

        private static void DumpType(TypeDefinition t, StringBuilder sb, string indent)
        {
            string kind = t.IsEnum ? "enum"
                : t.IsInterface ? "interface"
                : t.IsValueType ? "struct"
                : "class";

            sb.AppendLine(indent + kind + " " + t.FullName + " : " + (t.BaseType != null ? t.BaseType.FullName : "-"));

            if (t.IsEnum)
            {
                foreach (var f in t.Fields)
                {
                    if (f.HasConstant)
                        sb.AppendLine(indent + "    " + f.Name + " = " + f.Constant);
                }
                return;
            }

            foreach (var f in t.Fields)
                sb.AppendLine(indent + "    field  " + f.FullName);

            foreach (var p in t.Properties)
                sb.AppendLine(indent + "    prop   " + p.PropertyType.FullName + " " + p.Name);

            foreach (var m in t.Methods)
                sb.AppendLine(indent + "    method " + m.FullName);
        }
    }
}
