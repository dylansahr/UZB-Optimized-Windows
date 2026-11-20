using System;
using System.Collections.Generic;
using CodeImp.DoomBuilder.Map;

namespace CodeImp.DoomBuilder.BuilderModes
{
	// Plan against the original offsets, then record one undo only if a value
	// actually changes. Several visible FOF faces can share the same storage.
	internal sealed class SidedefTextureAlignment
	{
		private const string GLOBAL_X = "$offsetx";
		private const string GLOBAL_Y = "$offsety";
		private struct Value
		{
			public double Number;
			public double Period;
		}
		private readonly Dictionary<Sidedef, Dictionary<string, Value>> pending = new Dictionary<Sidedef, Dictionary<string, Value>>();
		private readonly Dictionary<Sidedef, HashSet<string>> protectedfields = new Dictionary<Sidedef, HashSet<string>>();
		private readonly HashSet<Sidedef> middleowners = new HashSet<Sidedef>();

		public void Protect(Sidedef side, params string[] names)
		{
			if(side == null) return;
			HashSet<string> fields;
			if(!protectedfields.TryGetValue(side, out fields)) protectedfields.Add(side, fields = new HashSet<string>());
			foreach(string name in names) fields.Add(name);
		}

		public void ProtectGlobal(Sidedef side, bool x, bool y)
		{
			if(x) Protect(side, GLOBAL_X);
			if(y) Protect(side, GLOBAL_Y);
		}

		// A shared source can satisfy only one face's independent UV constraint.
		// Choose the first connected face consistently instead of overwriting the
		// same offset again for every face visited around a loop.
		public bool ClaimMiddle(Sidedef side) { return middleowners.Add(side); }

		private static double Default(string name) { return name.StartsWith("scale", StringComparison.Ordinal) ? 1.0 : 0.0; }
		private static double Read(Sidedef side, string name)
		{
			if(name == GLOBAL_X) return side.OffsetX;
			if(name == GLOBAL_Y) return side.OffsetY;
			return side.Fields.GetValue(name, Default(name));
		}

		internal static bool Equivalent(double current, double proposed, double period = 0.0)
		{
			const double epsilon = 0.000001;
			if(Math.Abs(current - proposed) <= epsilon) return true;
			if(double.IsInfinity(period) || double.IsNaN(period)) return false;
			period = Math.Abs(period);
			if(period == 0.0) return false;
			double remainder = Math.Abs((current - proposed) % period);
			return remainder <= epsilon || period - remainder <= epsilon;
		}

		public void Set(Sidedef side, string name, double number, double period = 0.0)
		{
			if(side == null || side.IsDisposed || double.IsNaN(number) || double.IsInfinity(number)) return;
			HashSet<string> fields;
			if(protectedfields.TryGetValue(side, out fields) && fields.Contains(name)) return;
			Dictionary<string, Value> changes;
			if(Equivalent(Read(side, name), number, period))
			{
				if(pending.TryGetValue(side, out changes)) changes.Remove(name);
				return;
			}
			if(!pending.TryGetValue(side, out changes)) pending.Add(side, changes = new Dictionary<string, Value>());
			changes[name] = new Value { Number = number, Period = period };
		}

		public void SetGlobalX(Sidedef side, int value, double period) { Set(side, GLOBAL_X, value, period); }
		public void SetGlobalY(Sidedef side, int value, double period) { Set(side, GLOBAL_Y, value, period); }

		public HashSet<Sidedef> Apply(Action beforechange)
		{
			HashSet<Sidedef> changed = new HashSet<Sidedef>();
			bool started = false;
			foreach(KeyValuePair<Sidedef, Dictionary<string, Value>> side in pending)
			{
				if(side.Key.IsDisposed) continue;
				bool fieldsrecorded = false;
				foreach(KeyValuePair<string, Value> field in side.Value)
				{
					if(Equivalent(Read(side.Key, field.Key), field.Value.Number, field.Value.Period)) continue;
					if(!started)
					{
						beforechange();
						started = true;
					}
					if(field.Key == GLOBAL_X) side.Key.OffsetX = (int)field.Value.Number;
					else if(field.Key == GLOBAL_Y) side.Key.OffsetY = (int)field.Value.Number;
					else
					{
						if(!fieldsrecorded)
						{
							side.Key.Fields.BeforeFieldsChange();
							fieldsrecorded = true;
						}
						UniFields.SetFloat(side.Key.Fields, field.Key, field.Value.Number, Default(field.Key));
					}
					changed.Add(side.Key);
				}
			}
			return changed;
		}
	}
}
