using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Dynamic;
using System.Text;
using ViewModelPlus.ParsedEntities;

namespace ViewModelPlus
{
	internal sealed record PropertyDescriptor
	{
		private PropertyDescriptor()
		{
		}

		public static PropertyDescriptor Create(IFieldSymbol f, NotifyPropertyAttribute notifyPropertyAttr
			, IEnumerable<string> propertiesDependentOn
			, IEnumerable<string> alsoNotifyProperties)
		{
			var nestedAttrs = f.GetSymbolAttributes<NotifyNestedPropertyAttribute>();

			var pd = new PropertyDescriptor();

			var PropertyName = GeneratorUtils.CapitalizeFirstLetter(f.Name, out var modified);

			pd.PropertyName = PropertyName;
			pd.FieldNameBase = f.Name;
			pd.FieldNamePath = null;
			pd.FieldNameLValue = f.Name;
			pd.FieldNameRValue = f.Name;

			pd.TypeName = f.Type.ToDisplayString();
			pd.TypeNameWithNullity = pd.TypeName;

			pd.PrivateSetter = notifyPropertyAttr.PrivateSetter;

			if (f.Type.NullableAnnotation == NullableAnnotation.Annotated
				|| f.Type.SpecialType == SpecialType.System_Nullable_T)
				pd.IsNullable = true;


			pd.PropertiesDependentOn = propertiesDependentOn.ToEquatableSet();

			pd.AlsoNotifyProperties = alsoNotifyProperties.ToEquatableSet();

			pd.ValidationAttributes = f.GetValidationAttributes().Select(e => AttributeDescriptor.Create(e)).ToEquatableSet();

			var dispAttrs = f.GetAttribute("System.ComponentModel.DataAnnotations.DisplayAttribute");

			var displayAttribute = dispAttrs.Length > 0 ? dispAttrs[0] : null;

			pd.Label = "" + displayAttribute?.NamedArguments.SingleOrDefault(e => e.Key == "Name").Value.Value;
			pd.Description = "" + displayAttribute?.NamedArguments.SingleOrDefault(e => e.Key == "Description").Value.Value;

			var objectProbIsNullable = f.Type.NullableAnnotation == NullableAnnotation.Annotated;

			List<PropertyDescriptor> nestedProps = new();

			foreach (var nattr in nestedAttrs)
			{
				var npd = new PropertyDescriptor();

				//add this as nested property of its base one !

				var subProp = f.Type.GetPathProperty(nattr.Path);

				if (subProp == null)//we already reported this diagnostic
					continue;
				var subPropType = subProp.Type;

				if (objectProbIsNullable)
					npd.HasNullableBaseProperty = true;

				npd.BasePropertyName = PropertyName;
				npd.FieldNameBase = f.Name;
				npd.BaseObjectTypeName = pd.TypeName;
				npd.FieldNamePath = nattr.Path;
				npd.FieldNameLValue = npd.FieldNameBase + "." + npd.FieldNamePath;
				npd.FieldNameRValue = computeFieldNameRValue(npd, f.Type);

				npd.PropertyName = nattr.PropertyName;

				npd.PrivateSetter = notifyPropertyAttr.PrivateSetter;

				

				npd.TypeName = subPropType.ToDisplayString();

				if (objectProbIsNullable)
					npd.TypeNameWithNullity = propertyTypeWithNullity(subPropType);
				else
					npd.TypeNameWithNullity = npd.TypeName;

				npd.PropertiesDependentOn = nattr.DependsOn.ToEquatableSet();

				npd.AlsoNotifyProperties = nattr.AlsoNotify.ToEquatableSet();

				npd.ValidationAttributes = subProp.GetValidationAttributes().Select(e => AttributeDescriptor.Create(e)).ToEquatableSet();

				var dispAttrsNested = subProp.GetAttribute("System.ComponentModel.DataAnnotations.DisplayAttribute");

				var nDisplayAttribute = dispAttrsNested.Length > 0 ? dispAttrsNested[0] : null;

				npd.Label = "" + nDisplayAttribute?.NamedArguments.SingleOrDefault(e => e.Key == "Name").Value.Value;
				npd.Description = "" + nDisplayAttribute?.NamedArguments.SingleOrDefault(e => e.Key == "Description").Value.Value;

				npd.NestedProps = new PropertyDescriptor[0].ToEquatableSet();

				nestedProps.Add(npd);
			}

			pd.NestedProps = nestedProps.ToEquatableSet();

			return pd;
		}
		public string PropertyName { private set; get; }
		public string TypeName { private set; get; }
		public bool IsNullable { private set; get; } = false;
		public string TypeNameWithNullity { private set; get; }

		//nested property related attributes

		//If this is a nested property, this is the base property name
		public string? BasePropertyName { private set; get; } = null;
		public string? BaseObjectTypeName { private set; get; } = null;
		public bool HasNullableBaseProperty { private set; get; } = false;

		public string FieldNameBase { private set; get; }
		public string? FieldNamePath { private set; get; } = null;

		public string FieldNameLValue { private set; get; }

		public string FieldNameRValue { private set; get; }


		private static string computeFieldNameRValue(PropertyDescriptor pd, ITypeSymbol baseObjectType)
		{
			if (string.IsNullOrEmpty(pd.FieldNamePath))
				return pd.FieldNameBase;

			string fieldNamePathRValue = pd.FieldNamePath;

			if (pd.BaseObjectTypeName != null)
				fieldNamePathRValue = baseObjectType.GetPathPropertyRightPath(pd.FieldNamePath);

			if (pd.HasNullableBaseProperty)
				return pd.FieldNameBase + "?." + fieldNamePathRValue;
			else
				return pd.FieldNameBase + "." + fieldNamePathRValue;
		}

		public static string propertyTypeWithNullity(ITypeSymbol type)
		{
			if (type.IsReferenceType)
			{
				var newType = type.WithNullableAnnotation(NullableAnnotation.Annotated);
				return newType.ToDisplayString();
			}
			else if (type.IsValueType &&
				type.SpecialType != SpecialType.System_Nullable_T
				&& type.NullableAnnotation != NullableAnnotation.Annotated)
				return type.ToDisplayString() + "?";
			else//already is nullable
				return type.ToDisplayString();

		}


		public EquatableSet<string> PropertiesDependentOn;

		public EquatableSet<string> AlsoNotifyProperties;

		public string? Label { private set; get; }
		public string? Description { private set; get; }

		internal EquatableSet<AttributeDescriptor> ValidationAttributes { private set; get; }

		internal EquatableSet<PropertyDescriptor> NestedProps { private set; get; }

		internal bool PrivateSetter { private set; get; } = false;

		public bool HasValidator = false;
		public string? ValidatorName = null;

		internal bool NeedsValidation => HasValidator || ValidationAttributes.Count > 0;
	}
}
