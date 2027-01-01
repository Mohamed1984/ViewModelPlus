using System;
using System.Linq;
using System.Collections.Generic;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.ComponentModel;
using ViewModelPlus.ParsedEntities;

namespace ViewModelPlus;

internal partial class VMTemplate
{
    public VMTemplate(ViewModelAnalyzer analyzer)
    {
        var fullClassName = analyzer.ViewModelClass.FullClassName;

        var dotIndex = fullClassName.LastIndexOf('.');

        RefViewModelClass = dotIndex >= 0 ? fullClassName.Substring(dotIndex + 1) : fullClassName;

        NamespaceName = analyzer.ViewModelClass.NamespaceName;

        Options = analyzer.ViewModelClass.Attribute;

        namespaces.Add("System");
        namespaces.Add("System.ComponentModel");
        namespaces.Add("System.ComponentModel.DataAnnotations");

        if (!string.IsNullOrEmpty(NamespaceName))
            namespaces.Add(NamespaceName);

        var modelRefNamespaces = analyzer.ViewModelClass.ReferencedNamespaces;

        foreach (var ns in modelRefNamespaces)
        {
            namespaces.Add(ns);
        }

        PropertyDescriptors = analyzer.GetPropertyDescriptors(
            ref depManager, out modelValidatorName);

        AsyncTaskDescriptors = analyzer.GetAsyncTaskDescriptors().ToList();
        SynchronousMethodDescriptors = analyzer.GetSynchronousMethodDescriptors().ToList();

        ExceptionHandlers = analyzer.GetResolvedExceptionHandlers();

        HasErrorMessageProperty = ExceptionHandlers.Any(h => h.HasOutMessage);
    }

    public string RefViewModelClass { set; get; }

    private string NamespaceName;

    private HashSet<string> namespaces = new HashSet<string>();

    internal ExtendViewModelAttribute Options { private set; get; }

    internal IEnumerable<PropertyDescriptor> PropertyDescriptors { set; get; } = new List<PropertyDescriptor>();

    private string? modelValidatorName;

    internal IReadOnlyList<AsyncTaskDescriptor> AsyncTaskDescriptors { private set; get; } = Array.Empty<AsyncTaskDescriptor>();

    internal IReadOnlyList<SynchronousMethodDescriptor> SynchronousMethodDescriptors { private set; get; } = Array.Empty<SynchronousMethodDescriptor>();

    internal IReadOnlyList<ExceptionHandlerDescriptor> ExceptionHandlers { private set; get; } = Array.Empty<ExceptionHandlerDescriptor>();

    internal bool HasErrorMessageProperty { private set; get; }

    private PropertyDependencyManager depManager = new PropertyDependencyManager();

    private string GetSynchronousWrappers()
    {
        var source = new StringBuilder();

        foreach (var method in SynchronousMethodDescriptors)
        {
            source.AppendLine();
            source.AppendLine($"\t\tpublic {method.ReturnTypeName} {method.ModifiedMethodName}{method.GenericTypeParameterList}({method.ParameterListDeclaration})");
            foreach (var constraint in method.GenericConstraintClauses.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                source.AppendLine($"\t\t\t{constraint}");
            source.AppendLine("\t\t{");

            if (HasErrorMessageProperty)
            {
                source.AppendLine("\t\t\tif (__asyncTaskExceptionMessage != null)");
                source.AppendLine("\t\t\t\tAsyncTaskExceptionMessage = null;");
                source.AppendLine();
                source.AppendLine("\t\t\tstring? __pendingError = null;");
            }

            foreach (var initializer in method.OutParameterInitializers.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries))
                source.AppendLine($"\t\t\t{initializer}");

            if (!method.ReturnsVoid && ExceptionHandlers.Count > 0)
                source.AppendLine($"\t\t\t{method.ReturnTypeName} __result = default!;");

            if (ExceptionHandlers.Count == 0)
            {
                if (method.ReturnsVoid)
                    source.AppendLine($"\t\t\t{method.OriginalMethodName}({method.ParameterList});");
                else
                    source.AppendLine($"\t\t\treturn {method.OriginalMethodName}({method.ParameterList});");
            }
            else
            {
                source.AppendLine("\t\t\ttry");
                source.AppendLine("\t\t\t{");
                if (method.ReturnsVoid)
                    source.AppendLine($"\t\t\t\t{method.OriginalMethodName}({method.ParameterList});");
                else
                    source.AppendLine($"\t\t\t\t__result = {method.OriginalMethodName}({method.ParameterList});");
                source.AppendLine("\t\t\t}");

                foreach (var handler in ExceptionHandlers)
                {
                    source.AppendLine($"\t\t\tcatch ({handler.ExceptionTypeFullName} __ex)");
                    source.AppendLine("\t\t\t{");
                    if (handler.HasOutMessage)
                    {
                        source.AppendLine($"\t\t\t\t{handler.InvocationPrefix}HandleException(__ex, out string __msg);");
                        source.AppendLine("\t\t\t\tif (!string.IsNullOrEmpty(__msg))");
                        source.AppendLine("\t\t\t\t\t__pendingError = __msg;");
                    }
                    else
                    {
                        source.AppendLine($"\t\t\t\t{handler.InvocationPrefix}HandleException(__ex);");
                    }
                    source.AppendLine("\t\t\t}");
                }

                if (HasErrorMessageProperty)
                {
                    source.AppendLine();
                    source.AppendLine("\t\t\tif (__pendingError != null)");
                    source.AppendLine("\t\t\t\tAsyncTaskExceptionMessage = __pendingError;");
                }

                if (!method.ReturnsVoid)
                    source.AppendLine("\t\t\treturn __result;");
            }

            source.AppendLine("\t\t}");
        }

        return source.ToString();
    }

    public string nullitySymbol(PropertyDescriptor pd)
    {
        if (pd.HasNullableBaseProperty == false)
            return "";
        else
            return "?";
    }
}
