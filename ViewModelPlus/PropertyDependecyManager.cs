using System;
using System.Collections.Generic;
using System.Text;

namespace ViewModelPlus
{
	internal class PropertyDependecyManager
	{
		//key is property name
		//value is properties dependent on it
		private SortedDictionary<string, HashSet<string>> deps = new();

		public void AddDependecy(string independentProp,string dependentProp)
		{
			if (deps.ContainsKey(independentProp) == false)
			{
				var newSet= new HashSet<string>();
				newSet.Add(dependentProp);
				deps[independentProp] = newSet;
			}
			else
				deps[independentProp].Add(dependentProp);
		}

		public string[] GetPropertiesDependentOn(string propertyName)
		{
			if (deps.ContainsKey(propertyName) == false)
				return new string[0];

			return deps[propertyName].ToArray();
		}

	}
}
