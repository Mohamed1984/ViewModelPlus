using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ViewModelPlus;

namespace TestViewModelPlus
{
    [ExtendViewModel]
    public partial class Course
    {
        [StringLength(100)]
        public string Name { set; get; } = "";

        public string Code { set; get; } = "";

        public int Mark { set; get; }

        public DateTime? Date { set; get; }

        public Student OtherStudent { set; get; }
    }
}
