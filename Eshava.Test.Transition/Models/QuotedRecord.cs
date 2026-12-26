using Eshava.Core.Extensions;
using Eshava.Transition.Interfaces;

namespace Eshava.Test.Transition.Models
{
	public class QuotedRecord : IEmpty
	{
		public string Number { get; set; }
		public string Name { get; set; }
		public string Place { get; set; }

		public bool IsEmpty => Number.IsNullOrEmpty() && Name.IsNullOrEmpty() && Place.IsNullOrEmpty();
	}
}