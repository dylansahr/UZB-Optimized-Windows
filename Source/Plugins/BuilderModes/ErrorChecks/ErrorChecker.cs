
#region ================== Copyright (c) 2007 Pascal vd Heiden

/*
 * Copyright (c) 2007 Pascal vd Heiden, www.codeimp.com
 * This program is released under GNU General Public License
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 */

#endregion

#region ================== Namespaces

using System;
using System.Drawing;
using System.Threading;
using CodeImp.DoomBuilder.Map;

#endregion

namespace CodeImp.DoomBuilder.BuilderModes
{
	public class ErrorChecker : IComparable<ErrorChecker>
	{
		#region ================== Variables
		
		private int lastprogress;
		private int totalprogress = -1;
		protected ErrorCheckerAttribute attribs;
		private Action<ErrorResult> batchResultSink;
		private BlockMap<BlockEntry> batchBlockMap;
		
		#endregion
		
		#region ================== Properties
		
		public int TotalProgress { get { return totalprogress; } }
		internal static int MaxConcurrentChecks => Math.Max(1, Math.Min(4, Environment.ProcessorCount - 1));
		public virtual bool SkipCheck { get { return false; } }
		protected bool RunningInBatch { get { return batchResultSink != null; } }
		protected BlockMap<BlockEntry> AnalysisBlockMap { get { return batchBlockMap ?? BuilderPlug.Me.ErrorCheckForm.BlockMap; } }

		#endregion
		
		#region ================== Constructor / Destructor
		
		public ErrorChecker()
		{
			object[] attrs = this.GetType().GetCustomAttributes(typeof(ErrorCheckerAttribute), true);
			attribs = (ErrorCheckerAttribute)attrs[0];
		}
		
		#endregion
		
		#region ================== Methods
		
		public virtual void Run()
		{
			if(totalprogress < 0) throw new InvalidOperationException("You must set the total progress through the SetTotalProgress method before this check can be performed!");
			lastprogress = 0;
		}
		
		internal static BlockMap<BlockEntry> CreateBlockMap(MapSet map)
		{
			RectangleF area = MapSet.IncreaseArea(MapSet.CreateArea(map.Vertices), map.Things);
			var blockmap = new BlockMap<BlockEntry>(area);
			blockmap.AddLinedefsSet(map.Linedefs);
			blockmap.AddSectorsSet(map.Sectors);
			blockmap.AddThingsSet(map.Things);
			blockmap.AddVerticesSet(map.Vertices);
			return blockmap;
		}

		internal void RunForBatch(BlockMap<BlockEntry> blockmap, Action<ErrorResult> reportResult)
		{
			batchBlockMap = blockmap;
			batchResultSink = reportResult;
			Run();
		}

		protected void SubmitResult(ErrorResult result)
		{
			if(RunningInBatch) batchResultSink(result);
			else BuilderPlug.Me.ErrorCheckForm.SubmitResult(result);
		}
		
		protected void AddProgress(int amount)
		{
			if(amount < 0) amount = 0;
			if((lastprogress + amount) > totalprogress) throw new InvalidOperationException("Cannot exceed total progress amount!");
			lastprogress += amount;
			if(!RunningInBatch) BuilderPlug.Me.ErrorCheckForm.AddProgressValue(amount);
		}
		
		protected void SetTotalProgress(int totalprogress)
		{
			if(totalprogress < 0) throw new ArgumentOutOfRangeException("Total progress cannot be less than zero!");
			this.totalprogress = totalprogress;
		}

		protected bool YieldForCancellation()
		{
			if(RunningInBatch) return false;
			try
			{
				Thread.Sleep(0);
				return false;
			}
			catch(ThreadInterruptedException)
			{
				return true;
			}
		}
		
		public int CompareTo(ErrorChecker other)
		{
			return (other.attribs.Cost - this.attribs.Cost);
		}
		
		#endregion
	}
}
