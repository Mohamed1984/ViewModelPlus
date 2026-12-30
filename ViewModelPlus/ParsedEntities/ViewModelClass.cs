using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;

namespace ViewModelPlus.ParsedEntities
{
    internal sealed record ViewModelClass
    {
        public static ViewModelClass Create(
            INamedTypeSymbol classSymbol,
            ExtendViewModelAttribute attr,
            IEnumerable<ExceptionHandlerDescriptor>? externalGlobalsHandlers = null)
        {
            var ns = classSymbol.ContainingNamespace is null || classSymbol.ContainingNamespace.IsGlobalNamespace
                ? ""
                : classSymbol.ContainingNamespace.ToDisplayString();

            var result = new ViewModelClass
            {
                FullClassName = classSymbol.ToDisplayString(),
                NamespaceName = ns,
                Attribute = attr,
                ReferencedNamespaces = classSymbol.GetAllReferencedNamespaces().ToEquatableSet(),
                ExternalGlobalsHandlers = (externalGlobalsHandlers ?? Array.Empty<ExceptionHandlerDescriptor>()).ToEquatableSet()
            };
            return result;
        }

        public string FullClassName;

        public string NamespaceName;

        public ExtendViewModelAttribute Attribute;

        public EquatableSet<string> ReferencedNamespaces;

        public EquatableSet<ExceptionHandlerDescriptor> ExternalGlobalsHandlers;
    }
}
