using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace AutoPermits.Utilities;

public static class MethodUtil
{
    #region Lambdas

    private const string DisplayClassPrefix = "<>c__DisplayClass";
    private const string SharedDisplayClass = "<>c";
    private const string LambdaMethodInfix = "b__";
    private const string LocalFunctionInfix = "g__";
    private const string EnumerableStateMachineInfix = "d__";

    public static MethodInfo GetLambda(Type parentType, string parentMethod, Type[] parentArgs = null, int lambdaOrdinal = 0)
    {
        var parent = parentType.DeclaredMethod(parentMethod, parentArgs);
        if (parent == null)
            throw new Exception($"[{AutoPermitsModCore.ModName}] - Couldn't find parent method {parentType}::{parentMethod}");

        var parentId = GetMethodDebugId(parent);

        // Example: <>c__DisplayClass10_
        var displayClassPrefix = $"{DisplayClassPrefix}{parentId}_";

        // Example: <FillTab>b__0
        var lambdaNameShort = $"<{parent.Name}>{LambdaMethodInfix}{lambdaOrdinal}";

        // Capturing lambda
        var lambda = parentType.GetNestedTypes(AccessTools.all)
            .Where(t => t.Name.StartsWith(displayClassPrefix))
            .SelectMany(t => t.GetDeclaredMethods())
            .FirstOrDefault(m => m.Name == lambdaNameShort);

        // Example: <FillTab>b__10_0
        var lambdaNameFull = $"<{parent.Name}>{LambdaMethodInfix}{parentId}_{lambdaOrdinal}";

        // Non-capturing lambda
        lambda ??= AccessTools.Method(parentType, lambdaNameFull);

        // Non-capturing cached lambda
        if (lambda == null && AccessTools.Inner(parentType, SharedDisplayClass) is { } sharedDisplayClass)
            lambda = AccessTools.Method(sharedDisplayClass, lambdaNameFull);

        if (lambda == null)
            throw new Exception($"[{AutoPermitsModCore.ModName}] - Couldn't find lambda {lambdaOrdinal} in parent method {parentType}::{parent.Name} (parent method id: {parentId})");

        return lambda;
    }

    // Based on https://github.com/dotnet/roslyn/blob/main/src/Compilers/CSharp/Portable/Symbols/Synthesized/GeneratedNameKind.cs
    // and https://github.com/dotnet/roslyn/blob/main/src/Compilers/CSharp/Portable/Symbols/Synthesized/GeneratedNames.cs
    public static int GetMethodDebugId(MethodBase method)
    {
        string cur = null;

        try
        {
            // Try extract the debug id from the method body
            foreach (var inst in PatchProcessor.GetOriginalInstructions(method))
            {
                // Example class names: <>c__DisplayClass10_0 or <CompGetGizmosExtra>d__7
                if (inst.opcode == OpCodes.Newobj
                    && inst.operand is MethodBase m
                    && (cur = m.DeclaringType?.Name) != null)
                {
                    if (cur.StartsWith(DisplayClassPrefix))
                        return int.Parse(cur[DisplayClassPrefix.Length..].Until('_'));
                    if (cur.Contains(EnumerableStateMachineInfix))
                        return int.Parse(cur.After('>')[EnumerableStateMachineInfix.Length..]);
                }
                // Example method names: <FillTab>b__10_0 or <DoWindowContents>g__Start|55_1
                else if (
                    (inst.opcode == OpCodes.Ldftn || inst.opcode == OpCodes.Call)
                    && inst.operand is MethodBase f
                    // ReSharper disable once ConditionIsAlwaysTrueOrFalse
                    && (cur = f.Name) != null
                    && cur.StartsWith("<")
                    && cur.After('>').CharacterCount('_') == 3)
                {
                    if (cur.Contains(LambdaMethodInfix))
                        return int.Parse(cur.After('>')[LambdaMethodInfix.Length..].Until('_'));
                    if (cur.Contains(LocalFunctionInfix))
                        return int.Parse(cur.After('|').Until('_'));
                }
            }
        }
        catch (Exception e)
        {
            throw new Exception($"[{AutoPermitsModCore.ModName}] - Extracting debug id for {method.DeclaringType}::{method.Name} failed at {cur} with: {e.Message}");
        }

        throw new Exception($"[{AutoPermitsModCore.ModName}] - Couldn't determine debug id for parent method {method.DeclaringType}::{method.Name}");
    }

    private static string After(this string s, char c)
    {
        var index = s.IndexOf(c);
        if (index == -1)
            throw new ArgumentException($"[{AutoPermitsModCore.ModName}] - Char {c} not found in string {s}");
        return s[(index + 1)..];
    }

    private static string Until(this string s, char c)
    {
        var index = s.IndexOf(c);
        if (index == -1)
            throw new ArgumentException($"[{AutoPermitsModCore.ModName}] - Char {c} not found in string {s}");
        return s[..index];
    }

    private static MethodInfo[] GetDeclaredMethods(this Type type)
    {
        return type.GetMethods(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
    }

    #endregion

    #region MethodOf

    public static MethodInfo MethodOf(Delegate del) => del.Method;

    #endregion
}