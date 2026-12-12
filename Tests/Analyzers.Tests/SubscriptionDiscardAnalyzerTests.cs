using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace Hackathon26Win07.Analyzers.Tests
{
    public sealed class SubscriptionDiscardAnalyzerTests
    {
        const string Id = "H26W001";

        // R3.Unity は Unity に依存するのでコンパイルできない。同じ名前空間・同じ形の代わりを置く
        const string R3UnityStub = @"
namespace R3
{
    public static class UnityUIComponentExtensions
    {
        public static System.IDisposable SubscribeToText(this Observable<string> source, object text) => source.Subscribe(_ => { });
    }
}";

        // 捨てている: エラーになる
        [TestCase("s.Subscribe(x => { });", "Subscribe")]
        [TestCase("s.Subscribe();", "Subscribe")]
        [TestCase("s.Subscribe(x => { }, r => { });", "Subscribe")]
        [TestCase("((Observable<int>)s).Subscribe(new NullObserver());", "Subscribe")]
        [TestCase("Observable.Return(1).Subscribe(x => { });", "Subscribe")]
        [TestCase("s.SubscribeAwait(async (x, ct) => await Task.Yield());", "SubscribeAwait")]
        [TestCase("s.Select(x => x.ToString()).SubscribeToText(null);", "SubscribeToText")]
        [TestCase("nullable?.Subscribe(x => { });", "Subscribe")]
        [TestCase("Action a = () => s.Subscribe(x => { });", "Subscribe")]
        public void DiscardedSubscriptionIsError(string statement, string method)
        {
            var diagnostics = Analyze(statement);

            Assert.That(diagnostics.Select(d => d.Id), Is.EqualTo(new[] { Id }));
            Assert.That(diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
            Assert.That(diagnostics[0].GetMessage(), Does.StartWith($"{method} の戻り値を捨てています"));
        }

        // 戻り値を使っている、または R3 の購読ではない: 何も出ない
        [TestCase("s.Subscribe(x => { }).AddTo(bag);")]
        [TestCase("s.Subscribe(x => { }).AddTo(ref disposableBag);")]
        [TestCase("_ = s.Subscribe(x => { });")]
        [TestCase("var d = s.Subscribe(x => { }); d.Dispose();")]
        [TestCase("field = s.Subscribe(x => { });")]
        [TestCase("using (s.Subscribe(x => { })) { }")]
        [TestCase("Keep(s.Subscribe(x => { }));")]
        [TestCase("Func<IDisposable> f = () => s.Subscribe(x => { });")]
        [TestCase("Disposable.Combine(s.Subscribe(x => { }), s.Subscribe(x => { })).AddTo(bag);")]
        [TestCase("own.Subscribe();")]
        [TestCase("own.SubscribeAll();")]
        [TestCase("s.OnNext(1);")]
        public void UsedSubscriptionOrOtherCallIsAllowed(string statement)
        {
            Assert.That(Analyze(statement), Is.Empty);
        }

        [Test]
        public void ReturnedSubscriptionIsAllowed()
        {
            var diagnostics = AnalyzeSource(Wrap("", "IDisposable Make(Subject<int> s) => s.Subscribe(x => { });\nIDisposable Make2(Subject<int> s) { return s.Subscribe(x => { }); }"));

            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void ExpressionBodiedVoidMethodIsError()
        {
            var diagnostics = AnalyzeSource(Wrap("", "void Start(Subject<int> s) => s.Subscribe(x => { });"));

            Assert.That(diagnostics.Select(d => d.Id), Is.EqualTo(new[] { Id }));
        }

        [Test]
        public void PragmaCanSuppress()
        {
            var diagnostics = Analyze("#pragma warning disable H26W001\ns.Subscribe(x => { });\n#pragma warning restore H26W001");

            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void ErrorPointsAtTheCall()
        {
            var diagnostics = Analyze("s.Subscribe(x => { });");

            Assert.That(diagnostics[0].Location.SourceTree.ToString().Substring(diagnostics[0].Location.SourceSpan.Start, diagnostics[0].Location.SourceSpan.Length),
                Is.EqualTo("s.Subscribe(x => { })"));
        }

        static ImmutableArray<Diagnostic> Analyze(string statement)
        {
            return AnalyzeSource(Wrap(statement, ""));
        }

        static string Wrap(string statement, string members)
        {
            return @"
using System;
using System.Threading.Tasks;
using R3;

namespace Game
{
    sealed class NullObserver : Observer<int>
    {
        protected override void OnNextCore(int value) { }
        protected override void OnErrorResumeCore(Exception error) { }
        protected override void OnCompletedCore(Result result) { }
    }

    sealed class Own
    {
        public IDisposable Subscribe() => null;
        public IDisposable SubscribeAll() => null;
    }

    sealed class Sample
    {
        IDisposable field;
        CompositeDisposable bag = new CompositeDisposable();
        DisposableBag disposableBag;

        static void Keep(IDisposable d) { }

        void Run(Subject<int> s, Subject<int> nullable, Own own)
        {
" + statement + @"
        }
" + members + @"
    }
}";
        }

        static ImmutableArray<Diagnostic> AnalyzeSource(string source)
        {
            var compilation = CSharpCompilation.Create(
                "Sample",
                new[]
                {
                    CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp9)),
                    CSharpSyntaxTree.ParseText(R3UnityStub, new CSharpParseOptions(LanguageVersion.CSharp9)),
                },
                References.Value,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            var compileErrors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
            Assert.That(compileErrors, Is.Empty, "テスト用のコードがコンパイルできない");

            var diagnostics = compilation.WithAnalyzers(Analyzers.Value).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
            return diagnostics.Where(d => !d.IsSuppressed).ToImmutableArray();
        }

        static readonly Lazy<ImmutableArray<DiagnosticAnalyzer>> Analyzers = new Lazy<ImmutableArray<DiagnosticAnalyzer>>(() =>
        {
            var path = Path.Combine(RepositoryRoot.Value, "Assets", "Analyzers", "Hackathon26Win07.Analyzers.dll");
            Assert.That(File.Exists(path), Is.True, $"{path} がない。dotnet build Tools/Analyzers -c Release で作る");
            var assembly = Assembly.LoadFrom(path);
            var analyzers = assembly.GetTypes()
                .Where(t => typeof(DiagnosticAnalyzer).IsAssignableFrom(t) && !t.IsAbstract)
                .Select(t => (DiagnosticAnalyzer)Activator.CreateInstance(t))
                .ToImmutableArray();
            Assert.That(analyzers, Is.Not.Empty);
            return analyzers;
        });

        // .NET の標準ライブラリと、Unity が使う R3 とその依存の DLL
        static readonly Lazy<List<MetadataReference>> References = new Lazy<List<MetadataReference>>(() =>
        {
            var trusted = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator);
            var packages = Directory.GetDirectories(Path.Combine(RepositoryRoot.Value, "Assets", "Packages"))
                .Select(d => Path.Combine(d, "lib", Directory.Exists(Path.Combine(d, "lib", "netstandard2.1")) ? "netstandard2.1" : "netstandard2.0"))
                .Where(Directory.Exists)
                .SelectMany(d => Directory.GetFiles(d, "*.dll"))
                .ToList();
            var packageNames = new HashSet<string>(packages.Select(Path.GetFileName));
            return trusted.Where(p => !packageNames.Contains(Path.GetFileName(p)))
                .Concat(packages)
                .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
                .ToList();
        });

        static readonly Lazy<string> RepositoryRoot = new Lazy<string>(() =>
        {
            var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, "Assets")))
            {
                directory = directory.Parent;
            }
            Assert.That(directory, Is.Not.Null, "Assets フォルダのあるリポジトリのルートが見つからない");
            return directory.FullName;
        });
    }
}
