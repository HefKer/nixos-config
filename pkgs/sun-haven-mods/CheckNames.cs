// CheckNames MANAGED CORE DLL...: fails when a mod uses a type or member the installed game doesn't have, or takes a struct for a class.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

static class CheckNames
{
    static int Main(string[] args)
    {
        var resolver = new DefaultAssemblyResolver();
        foreach (var dir in resolver.GetSearchDirectories()) resolver.RemoveSearchDirectory(dir);
        resolver.AddSearchDirectory(args[0]);
        resolver.AddSearchDirectory(args[1]);
        var missing = 0;
        foreach (var file in args.Skip(2))
        {
            var module = ModuleDefinition.ReadModule(file, new ReaderParameters { AssemblyResolver = resolver });
            var names = module.GetTypeReferences().Cast<MemberReference>().Concat(module.GetMemberReferences()).ToList();
            var gone = names.Where(n => !Found(n)).ToList();
            foreach (var n in gone) Console.WriteLine(Path.GetFileName(file) + ": not in the game: " + n.FullName);
            var swapped = Signatures(module).SelectMany(Plain).Where(Swapped).Select(t => t.FullName).Distinct().ToList();
            foreach (var n in swapped) Console.WriteLine(Path.GetFileName(file) + ": struct in one, class in the other: " + n);
            Console.WriteLine(Path.GetFileName(file) + ": " + names.Count + " names checked, " + gone.Count + " missing, " + swapped.Count + " of the wrong kind");
            missing += gone.Count + swapped.Count;
        }
        return missing == 0 ? 0 : 1;
    }

    // Only a signature says struct or class; a bare type reference reads as a class either way.
    static IEnumerable<TypeReference> Signatures(ModuleDefinition module)
    {
        var methods = module.GetTypes().SelectMany(t => t.Methods).ToList();
        var members = module.GetMemberReferences().Concat(methods).Concat(module.GetTypes().SelectMany(t => t.Fields));
        foreach (var member in members)
        {
            if (member.DeclaringType is TypeSpecification) yield return member.DeclaringType;
            var field = member as FieldReference;
            if (field != null) yield return field.FieldType;
            var method = member as MethodReference;
            if (method == null) continue;
            yield return method.ReturnType;
            foreach (var p in method.Parameters) yield return p.ParameterType;
        }
        foreach (var body in methods.Where(m => m.HasBody).Select(m => m.Body))
        {
            foreach (var v in body.Variables) yield return v.VariableType;
            foreach (var call in body.Instructions.Select(i => i.Operand).OfType<GenericInstanceMethod>())
                foreach (var a in call.GenericArguments) yield return a;
        }
    }

    // The named types inside a signature: List<Stat>[] gives Stat.
    static IEnumerable<TypeReference> Plain(TypeReference t)
    {
        var generic = t as GenericInstanceType;
        if (generic != null)
            foreach (var inner in generic.GenericArguments.SelectMany(Plain)) yield return inner;
        var wrapped = t as TypeSpecification;
        if (wrapped == null) yield return t;
        else if (generic == null)
            foreach (var inner in Plain(wrapped.ElementType)) yield return inner;
    }

    static bool Swapped(TypeReference t)
    {
        if (t is GenericParameter || t.MetadataType == MetadataType.Void || !Found(t)) return false;
        return t.Resolve().IsValueType != t.IsValueType;
    }

    static bool Found(MemberReference n)
    {
        try { return n.Resolve() != null; }
        catch (AssemblyResolutionException) { return false; }
    }
}
