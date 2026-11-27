using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record AttributeDescriptor
	{
		private AttributeDescriptor() { }
		public string ClassName { private set; get; }
		public EquatableSet<string> ConstructorArguments { private set; get; }
		public EquatableSet<AttributePropertyValue> Properties { private set; get; }

		public static AttributeDescriptor Create(AttributeData attributeData)
		{
			var ad=new AttributeDescriptor();
			ad.ClassName = attributeData.AttributeClass.ToDisplayString();
			List<string> constructorArguments = new();
			foreach(var ca in attributeData.ConstructorArguments)
			{
				var val = "" + ca.ToCSharpString();
				constructorArguments.Add(val);
			}
			ad.ConstructorArguments = constructorArguments.ToEquatableSet();
			List<AttributePropertyValue> properties = new();
			foreach(var pv in attributeData.NamedArguments)
			{
				var name = pv.Key;
				var value = "" + pv.Value.ToCSharpString();
				properties.Add(new AttributePropertyValue
				{
					Name = name,
					Value = value
				});
			}
			ad.Properties = properties.ToEquatableSet();
			return ad;
		}
	}

	internal sealed record AttributePropertyValue
	{
		public string Name;
		public string Value;
	}
}
