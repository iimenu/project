/*
 * ii Reborn
 * Copyright (C) 2026 @corgisolutions
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * Do not remove this notice.
 */
using Mono.Cecil;

namespace iiMenu.Loader
{
    internal static class PluginIdentity
    {
        internal const string PluginTypeName = "iiMenu.Plugin";

        internal static bool ContainsPlugin(string path)
        {
            using (AssemblyDefinition assembly = AssemblyDefinition.ReadAssembly(path))
            {
                foreach (ModuleDefinition module in assembly.Modules)
                {
                    TypeDefinition type = module.GetType(PluginTypeName);
                    if (type == null) continue;
                    foreach (CustomAttribute attribute in type.CustomAttributes)
                        if (attribute.AttributeType.FullName == "BepInEx.BepInPlugin") return true;
                }
            }
            return false;
        }
    }
}
