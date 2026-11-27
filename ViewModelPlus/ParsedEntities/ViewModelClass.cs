using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record ViewModelClass
	{
		public static ViewModelClass Create(INamedTypeSymbol classSymbol,
			ExtendViewModelAttribute attr)
		{
			var result = new ViewModelClass
			{
				FullClassName = classSymbol.ToDisplayString(),
				Attribute = attr,
				ReferencedNamespaces = classSymbol.GetAllReferencedNamespaces().ToEquatableSet()
			};
			return result;
		}

		public string FullClassName;

		public ExtendViewModelAttribute Attribute;

		public EquatableSet<string> ReferencedNamespaces;
	}
}
