using System;
using System.Linq;
using System.Collections.Generic;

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

    internal IReadOnlyList<ExceptionHandlerDescriptor> ExceptionHandlers { private set; get; } = Array.Empty<ExceptionHandlerDescriptor>();

    internal bool HasErrorMessageProperty { private set; get; }

    private PropertyDependencyManager depManager = new PropertyDependencyManager();

    public string nullitySymbol(PropertyDescriptor pd)
    {
        if (pd.HasNullableBaseProperty == false)
            return "";
        else
            return "?";
    }
}
