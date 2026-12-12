using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Hackathon26Win07.Analyzers
{
    // R3 の購読の戻り値を、使わずに捨てている呼び出しをエラーにする（チーム開発の決定事項 10.4）。
    // 捨てた購読は、所有者の Scope が破棄されても残り、2回目の営業で処理が重なったり、破棄された View に触ったりする。
    //
    // 対象: R3 の名前空間にあり、名前が Subscribe で始まり、IDisposable を返すメソッド（R3.Unity の SubscribeToText なども含む）。
    // 出す: 呼び出しが戻り値を使わない単独の文になっているとき。
    // 出さない: AddTo・`_ =`・代入・return・引数渡し・using など、戻り値を使っているとき。
    // `_ =` は「捨ててよい」と判断した印として認め、判断の確認はレビューに任せる。
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class SubscriptionDiscardAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "H26W001";

        static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            DiagnosticId,
            "R3 の購読の戻り値を捨てている",
            "{0} の戻り値を捨てています。AddTo で所有者の寿命に結び付けるか、捨ててよいなら `_ =` で明示してください",
            "Reliability",
            DiagnosticSeverity.Error,
            isEnabledByDefault: true,
            description: "捨てた購読は所有者が破棄されても残り、処理の重複・破棄済みの View への操作・メモリの解放漏れを起こす（チーム開発の決定事項 10.4）。");

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var disposable = start.Compilation.GetTypeByMetadataName("System.IDisposable");
                if (disposable == null)
                {
                    return;
                }
                start.RegisterOperationAction(c => AnalyzeStatement(c, disposable), OperationKind.ExpressionStatement);
            });
        }

        static void AnalyzeStatement(OperationAnalysisContext context, INamedTypeSymbol disposable)
        {
            var expression = ((IExpressionStatementOperation)context.Operation).Operation;
            // source?.Subscribe(...) は、null でないときの呼び出しを見る
            while (expression is IConditionalAccessOperation conditional)
            {
                expression = conditional.WhenNotNull;
            }
            if (!(expression is IInvocationOperation invocation))
            {
                return;
            }
            var method = invocation.TargetMethod;
            if (!method.Name.StartsWith("Subscribe", StringComparison.Ordinal)
                || !IsInR3Namespace(method.ContainingNamespace)
                || !IsDisposable(method.ReturnType, disposable))
            {
                return;
            }
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), method.Name));
        }

        static bool IsInR3Namespace(INamespaceSymbol ns)
        {
            for (; ns != null && !ns.IsGlobalNamespace; ns = ns.ContainingNamespace)
            {
                if (ns.ContainingNamespace.IsGlobalNamespace)
                {
                    return ns.Name == "R3";
                }
            }
            return false;
        }

        static bool IsDisposable(ITypeSymbol type, INamedTypeSymbol disposable)
        {
            if (SymbolEqualityComparer.Default.Equals(type, disposable))
            {
                return true;
            }
            foreach (var i in type.AllInterfaces)
            {
                if (SymbolEqualityComparer.Default.Equals(i, disposable))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
