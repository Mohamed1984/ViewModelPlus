using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record ClassModelValidator
	{
		private ClassModelValidator() { }
		public string FullClassName { private set; get; }
		public string MethodName { private set; get; }

		public string ReturnType { private set; get; }

		//public Location? Location { private set; get; }
		public ModelValidatorAttribute Attribute { get; set; }

		public static ClassModelValidator Create(IMethodSymbol m, ModelValidatorAttribute attribute)//, DiagnosticCollector diagnostic)
		{
			var className = m.ContainingType.ToDisplayString();
			var methodName = m.Name;

			return new ClassModelValidator
			{
				FullClassName = className,
				MethodName = methodName,
				Attribute = attribute,
				ReturnType = m.ReturnType.ToDisplayString(),
			};
		}
	}
}
