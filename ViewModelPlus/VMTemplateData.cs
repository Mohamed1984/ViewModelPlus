
using System;
using System.Linq;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System.ComponentModel;

namespace ViewModelPlus
{
	internal partial class VMTemplate
	{
		public VMTemplate(ViewModelAnalyzer analyzer)
		{
			var fullClassName = analyzer.ViewModelClass.FullClassName;

			var dotIndex = analyzer.ViewModelClass.FullClassName.LastIndexOf('.');

			RefViewModelClass=fullClassName.Substring(dotIndex + 1);

			NamespaceName = fullClassName.Substring(0, dotIndex);

			Options = analyzer.ViewModelClass.Attribute;

			namespaces.Add("System");
			namespaces.Add("System.ComponentModel");
			namespaces.Add("System.ComponentModel.DataAnnotations");

			namespaces.Add(NamespaceName);

			//foreach (var ns in ReferencedNamespaces)
			//	namespaces.Add(ns);
			var modelRefNamespaces = analyzer.ViewModelClass.ReferencedNamespaces;

			foreach (var ns in modelRefNamespaces)
			{
				namespaces.Add(ns);
			}

			PropertyDescriptors = analyzer.GetPropertyDescriptors(
				ref depManager, out modelValidatorName);

			AsyncTaskDescriptors = analyzer.GetAsyncTaskDescriptors();
		}

		//public int GenerationCounter = 0;

		public string RefViewModelClass { set; get; }

		private string NamespaceName;

		private HashSet<string> namespaces = new HashSet<string>();

		//public string[] ReferencedNamespaces { set; get; }

		internal ExtendViewModelAttribute Options {private set; get; }

		internal IEnumerable<PropertyDescriptor> PropertyDescriptors { set; get; } = new List<PropertyDescriptor>();
		//private IEnumerable<ObjectPropertyDescriptor> ObjectPropertyDescriptors { set; get; } = new List<ObjectPropertyDescriptor>();

		private string? modelValidatorName;

		internal IEnumerable<AsyncTaskDescriptor> AsyncTaskDescriptors {private set; get; } = new List<AsyncTaskDescriptor>();

		private PropertyDependecyManager depManager = new PropertyDependecyManager();
		

		//public string propertyTypeWithNullity(PropertyDescriptor pd)
		//{
		//	if (pd.HasNullableBaseProperty == false)
		//		return pd.TypeName;
			
		//	if (pd.Type.IsReferenceType)
		//	{
		//		var newType = pd.Type.WithNullableAnnotation(NullableAnnotation.Annotated);
		//		return newType.ToDisplayString();
		//	}
		//	else if (pd.Type.IsValueType &&
		//		pd.Type.SpecialType != SpecialType.System_Nullable_T
		//		&& pd.Type.NullableAnnotation!=NullableAnnotation.Annotated)
		//	{
		//		var nullable = _context.Compilation.GetSpecialType(SpecialType.System_Nullable_T);
		//		var newType = nullable.Construct(pd.Type);
		//		return newType.ToDisplayString();
		//	}
		//	else
		//	{
		//		return pd.Type.ToDisplayString();
		//	}
		//}

		public string nullitySymbol(PropertyDescriptor pd)
		{
			if (pd.HasNullableBaseProperty == false)
				return "";
			else
				return "?";
		}

		private void scratch()
		{
			//PropertyDescriptor prop = null;

			//foreach(var vattr in prop.ValidationAttributes)
			//{
			//	vattr.NamedArguments[0].Value.ToCSharpString();
			//}
		}
	}
}