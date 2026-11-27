//using System;
//using System.Collections.Generic;
//using System.Text;

//namespace ViewModelPlus.ParsedEntities
//{
//	internal record PropertyAlsoNotify:IEquatable<PropertyAlsoNotify>
//	{
//		public string FullClassName { get; set; }
//		public string FieldName { get; set; }
//		public AlsoNotifyAttribute Attribute { get; set; }

//		bool IEquatable<PropertyAlsoNotify>.Equals(PropertyAlsoNotify other)
//		{
//			if ((FullClassName, FieldName) != (other.FullClassName, other.FieldName))
//				return false;
//			return Attribute.Equals(other.Attribute);
//		}
//	}
//}
