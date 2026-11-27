using Microsoft.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record NotifiedTask
	{
		private NotifiedTask() { }
		public string FullClassName { get; set; }
		public string MethodName { get; set; }
		public NotifyTaskAttribute Attribute { get; set; }

		public AsyncTaskDescriptor AsyncTaskDescriptor { get; set; }

		public static NotifiedTask Create(IMethodSymbol m,NotifyTaskAttribute attribute)
		{
			var returnType = m.ReturnType as INamedTypeSymbol;

			AsyncTaskDescriptor desc = new();


			desc.OriginalMethodName = m.Name;
			desc.ModifiedMethodName =GeneratorUtils.CapitalizeFirstLetter(m.Name, out var modified);
			

			if (returnType.IsGenericType == false)
				desc.PureReturnTypeName = null;
			else
				desc.PureReturnTypeName = returnType.TypeArguments[0].ToDisplayString();

			var paramsDeclStr = "";

			var paramsStr = "";

			for (int i = 0; i < m.Parameters.Length; i++)
			{
				var param = m.Parameters[i];
				paramsDeclStr += param.ToDisplayString();

				paramsStr += param.Name;
				if (i < m.Parameters.Length - 1)
				{
					paramsDeclStr += ",";
					paramsStr += ",";
				}
			}

			desc.ParameterListDeclaration = paramsDeclStr;

			desc.ParameterList = paramsStr;

			return new NotifiedTask
			{
				FullClassName = m.ContainingType.ToDisplayString(),
				AsyncTaskDescriptor = desc,
				MethodName = m.Name,
				Attribute = attribute,
			};
		}
		//bool IEquatable<NotifiedTask>.Equals(NotifiedTask other)
		//{
		//	if ((FullClassName, MethodName) != (other.FullClassName, other.MethodName))
		//		return false;
		//	if (AsyncTaskDescriptor.Equals(other.AsyncTaskDescriptor) == false)
		//		return false;
		//	return Attribute.Equals(other.Attribute);
		//}
	}
}
