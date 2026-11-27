//using Microsoft.CodeAnalysis;
//using System;
//using System.Collections.Generic;
//using System.Text;

//namespace ViewModelPlus
//{
//	internal static class AttributeConversionExtensions
//	{
//		public static ExtendViewModelAttribute? ToExtendViewModelAttribute(this AttributeData attributeData)
//		{
//			var attr = new ExtendViewModelAttribute();
//			foreach(var na in attributeData.NamedArguments)
//			{
//				if (na.Key == nameof(attr.Validate))
//				{
//					if (na.Value.Value is not bool v)
//						return null;
//					else
//						attr.Validate=v;
//				}
//				if(na.Key==nameof(attr.GeneratePropertyDescriptions))
//				{
//					if (na.Value.Value is not bool g)
//						return null;
//					else
//						attr.GeneratePropertyDescriptions=g;
//				}
//			}
//			return attr;
//		}
//	}
//}
