using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ViewModelPlus;

namespace TestViewModelPlus
{
    [ExtendViewModel(Validate = true,EmptyFormInitialValidationState =false,
		GeneratePropertyLabels =true,HandleAsyncTaskExceptions =false)]
    public partial class Student
	{
		[Range(0,34)]
		[NotifyProperty()]
		[AlsoNotify("Name","CourseName")]
		[Display(Name ="Id",Description ="Id description")]
		private int _id;

		[PropertyValidator(nameof(Id))]
		public bool validateId(int val)
		{
			return true;
		}

		partial void OnIdChanged(int newValue)
		{
			throw new NotImplementedException();
		}

		[NotifyProperty]
		[DependsOn("Id")]
		[StringLength(3,ErrorMessage ="abc")]
		[Display(Name ="aaa")]
		private string _name="";


		[NotifyProperty]
		[NotifyNestedProperty("CourseName", "Name")]
		[NotifyNestedProperty("CourseCode", "Code")]
		[NotifyNestedProperty("CourseOtherStudent", "OtherStudent")]
		[NotifyNestedProperty("CourseMark", "Mark")]
		[NotifyNestedProperty("CourseDate", "Date")]
		private Course? _course;

		[ModelValidator]
		private bool validateModel()
		{
			return true;
		}

		[NotifyTask]
		private async Task<bool> f1(int a,bool b)
		{
			return true;
		}

		[NotifyTask]
		private async Task f2(int a, bool b)
		{
			return;
		}

		[NotifyExceptions]
		private bool parseStudentId(string value, out int id)
		{
			id = int.Parse(value);
			return true;
		}
	}
}
