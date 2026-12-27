// CheckNames MANAGED CORE DLL...: fails when a mod uses a type or member the installed game doesn't have.
using System;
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
            Console.WriteLine(Path.GetFileName(file) + ": " + names.Count + " names checked, " + gone.Count + " missing");
            missing += gone.Count;
        }
        return missing == 0 ? 0 : 1;
    }

    static bool Found(MemberReference n)
    {
        try { return n.Resolve() != null; }
        catch (AssemblyResolutionException) { return false; }
    }
}
