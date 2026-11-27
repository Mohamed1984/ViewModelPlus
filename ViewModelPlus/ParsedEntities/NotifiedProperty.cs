using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using System;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus.ParsedEntities
{
	internal sealed record NotifiedProperty //: IEquatable<NotifiedProperty>
	{
		private NotifiedProperty() { }
		public string FullClassName { get; set; }
		public string FieldName { get; set; }
		public string TypeName { set; get; }
		public NotifyPropertyAttribute Attribute { get; set; }

		public PropertyDescriptor PropertyDescriptor { private set; get; }

		public static NotifiedProperty Create(IFieldSymbol fieldSymbol, NotifyPropertyAttribute attribute,
			AlsoNotifyAttribute? alsoNotify,DependsOnAttribute? dependsOn)
		{
			var className = fieldSymbol.ContainingType.ToDisplayString();

			var pd = PropertyDescriptor.Create(fieldSymbol, attribute,
				dependsOn?.OtherProperties ?? [], alsoNotify?.OtherProperties ?? []);

			return new NotifiedProperty
			{
				FullClassName = className,
				FieldName = fieldSymbol.ToDisplayString(),
				TypeName = fieldSymbol.Type.ToDisplayString(),
				Attribute = attribute,
				PropertyDescriptor = pd
			};
		}
	}
}
