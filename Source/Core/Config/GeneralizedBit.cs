using System;

namespace CodeImp.DoomBuilder.Config
{
	/// <summary>
	/// Option value in generalized types.
	/// </summary>
	public class GeneralizedBit : INumberedTitle, IComparable<GeneralizedBit>
	{
		#region ================== Constants

		#endregion

		#region ================== Variables

		private int index;
		private string title;

		#endregion

		#region ================== Properties

		public int Index { get { return index; } }
		public string Title { get { return title; } }

		#endregion

		#region ================== Constructor / Disposer

		internal GeneralizedBit(int index, string title)
		{
			this.index = index;
			this.title = title;
			
			GC.SuppressFinalize(this);
		}

		#endregion

		#region ================== Methods

		public override string ToString()
		{
			return title;
		}

		public int CompareTo(GeneralizedBit other)
		{
			if(this.index < other.index) return -1;
			else if(this.index > other.index) return 1;
			else return 0;
		}
		
		#endregion
	}
}
