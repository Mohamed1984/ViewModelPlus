using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using ViewModelPlus.ParsedEntities;

namespace ViewModelPlus
{
    internal sealed record PropertyDescriptor
    {
        private PropertyDescriptor() { }

        public static PropertyDescriptor Create(
            IFieldSymbol field,
            NotifyPropertyAttribute notifyPropertyAttr,
            IEnumerable<string> propertiesDependentOn,
            IEnumerable<string> alsoNotifyProperties)
        {
            var propertyName = GeneratorUtils.CapitalizeFirstLetter(field.Name, out _);
            var baseTypeName = field.Type.ToDisplayString();
            var isBaseNullable = IsNullableType(field.Type);
            var (label, description) = ExtractDisplayMetadata(field);

            var nestedAttrs = field.GetSymbolAttributes<NotifyNestedPropertyAttribute>();
            var nestedProps = new List<PropertyDescriptor>(nestedAttrs.Length);

            foreach (var nattr in nestedAttrs)
            {
                var subProp = field.Type.GetPathProperty(nattr.Path);
                if (subProp is null) // diagnostic already reported
                    continue;

                var subPropType = subProp.Type;
                var subPropTypeName = subPropType.ToDisplayString();
                var fieldNameRValue = ComputeFieldNameRValue(field.Name, nattr.Path, field.Type, isBaseNullable);
                var hasNullConditionalAccess = isBaseNullable || fieldNameRValue.Contains("?.");
                var isSubPropNullable = hasNullConditionalAccess || IsNullableType(subPropType);
                var (nestedLabel, nestedDescription) = ExtractDisplayMetadata(subProp);

                nestedProps.Add(new PropertyDescriptor
                {
                    PropertyName = nattr.PropertyName,
                    TypeName = subPropTypeName,
                    IsNullable = isSubPropNullable,
                    TypeNameWithNullity = hasNullConditionalAccess
                        ? GetPropertyTypeWithNullity(subPropType)
                        : subPropTypeName,
                    BasePropertyName = propertyName,
                    BaseObjectTypeName = baseTypeName,
                    HasNullableBaseProperty = isBaseNullable,
                    FieldNameBase = field.Name,
                    FieldNamePath = nattr.Path,
                    FieldNameLValue = $"{field.Name}.{nattr.Path}",
                    FieldNameRValue = fieldNameRValue,
                    PrivateSetter = notifyPropertyAttr.PrivateSetter,
                    PropertiesDependentOn = nattr.DependsOn.ToEquatableSet(),
                    AlsoNotifyProperties = nattr.AlsoNotify.ToEquatableSet(),
                    ValidationAttributes = subProp.GetValidationAttributes()
                        .Select(AttributeDescriptor.Create)
                        .ToEquatableSet(),
                    Label = nestedLabel,
                    Description = nestedDescription,
                    NestedProps = EquatableSet<PropertyDescriptor>.Empty
                });
            }

            return new PropertyDescriptor
            {
                PropertyName = propertyName,
                TypeName = baseTypeName,
                IsNullable = isBaseNullable,
                TypeNameWithNullity = baseTypeName,
                FieldNameBase = field.Name,
                FieldNamePath = null,
                FieldNameLValue = field.Name,
                FieldNameRValue = field.Name,
                PrivateSetter = notifyPropertyAttr.PrivateSetter,
                PropertiesDependentOn = propertiesDependentOn.ToEquatableSet(),
                AlsoNotifyProperties = alsoNotifyProperties.ToEquatableSet(),
                ValidationAttributes = field.GetValidationAttributes()
                    .Select(AttributeDescriptor.Create)
                    .ToEquatableSet(),
                Label = label,
                Description = description,
                NestedProps = nestedProps.Count == 0
                    ? EquatableSet<PropertyDescriptor>.Empty
                    : nestedProps.ToEquatableSet()
            };
        }

        public string PropertyName { get; set; } = "";
        public string TypeName { get; set; } = "";
        public bool IsNullable { get; set; }
        public string TypeNameWithNullity { get; set; } = "";

        // Nested property metadata
        public string? BasePropertyName { get; set; }
        public string? BaseObjectTypeName { get; set; }
        public bool HasNullableBaseProperty { get; set; }

        public string FieldNameBase { get; set; } = "";
        public string? FieldNamePath { get; set; }
        public string FieldNameLValue { get; set; } = "";
        public string FieldNameRValue { get; set; } = "";

        public EquatableSet<string> PropertiesDependentOn { get; set; } = EquatableSet<string>.Empty;
        public EquatableSet<string> AlsoNotifyProperties { get; set; } = EquatableSet<string>.Empty;

        public string? Label { get; set; }
        public string? Description { get; set; }

        internal EquatableSet<AttributeDescriptor> ValidationAttributes { get; set; } = EquatableSet<AttributeDescriptor>.Empty;
        internal EquatableSet<PropertyDescriptor> NestedProps { get; set; } = EquatableSet<PropertyDescriptor>.Empty;

        internal bool PrivateSetter { get; set; }

        public bool HasValidator { get; set; }
        public string? ValidatorName { get; set; }

        internal bool NeedsValidation => HasValidator || ValidationAttributes.Count > 0;

        public PropertyDescriptor WithValidator(string validatorName) =>
            this with { HasValidator = true, ValidatorName = validatorName };

        private static bool IsNullableType(ITypeSymbol type)
        {
            return type.NullableAnnotation == NullableAnnotation.Annotated
                || type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        }

        private static (string? Label, string? Description) ExtractDisplayMetadata(ISymbol symbol)
        {
            var displayAttrs = symbol.GetAttribute("System.ComponentModel.DataAnnotations.DisplayAttribute");
            if (displayAttrs.Length == 0)
                return (null, null);

            string? label = null;
            string? description = null;
            foreach (var arg in displayAttrs[0].NamedArguments)
            {
                if (arg.Key == "Name")
                    label = arg.Value.Value?.ToString();
                else if (arg.Key == "Description")
                    description = arg.Value.Value?.ToString();
            }

            return (label, description);
        }

        private static string ComputeFieldNameRValue(
            string fieldNameBase,
            string? fieldNamePath,
            ITypeSymbol baseObjectType,
            bool hasNullableBaseProperty)
        {
            if (string.IsNullOrEmpty(fieldNamePath))
                return fieldNameBase;

            var rightPath = baseObjectType.GetPathPropertyRightPath(fieldNamePath!);
            return hasNullableBaseProperty
                ? $"{fieldNameBase}?.{rightPath}"
                : $"{fieldNameBase}.{rightPath}";
        }

        public static string GetPropertyTypeWithNullity(ITypeSymbol type)
        {
            if (type.IsReferenceType)
                return type.WithNullableAnnotation(NullableAnnotation.Annotated).ToDisplayString();

            if (type.IsValueType
                && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
                && type.NullableAnnotation != NullableAnnotation.Annotated)
            {
                return type.ToDisplayString() + "?";
            }

            return type.ToDisplayString();
        }
    }
}