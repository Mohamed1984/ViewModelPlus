using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record PropertyValidator //: IEquatable<PropertyValidator>
	{
		private PropertyValidator() { }
		public string FullClassName { private set; get; }
		public string MethodName { private set; get; }

		public PropertyValidatorAttribute Attribute { private set; get; }

		public string ReturnType { private set; get; }
		public string? ParameterType { private set; get; }
		public string? ParameterName { private set; get; }

		public Location Location { private set; get; }

		public static PropertyValidator Create(IMethodSymbol m, PropertyValidatorAttribute attribute)//, DiagnosticCollector diagnostic)
		{
			var className = m.ContainingType.ToDisplayString();
			var methodName = m.Name;

			return new PropertyValidator
			{
				FullClassName = className,
				MethodName = methodName,
				ReturnType = m.ReturnType.ToDisplayString(),
				ParameterType = m.Parameters.Length == 1 ? m.Parameters[0].Type.ToDisplayString() : null,
				ParameterName = m.Parameters.Length == 1 ? m.Parameters[0].ToDisplayString() : null,
				Attribute = attribute,
				Location = m.Locations.FirstOrDefault() ?? Location.None
			};
		}
	}
}
