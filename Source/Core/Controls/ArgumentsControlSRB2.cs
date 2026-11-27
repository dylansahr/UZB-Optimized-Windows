#region ================== Namespaces

using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CodeImp.DoomBuilder.Config;
using CodeImp.DoomBuilder.GZBuilder.Data;
using CodeImp.DoomBuilder.Geometry;
using CodeImp.DoomBuilder.Map;
using CodeImp.DoomBuilder.Types;
using CodeImp.DoomBuilder.GZBuilder;

#endregion

namespace CodeImp.DoomBuilder.Controls
{
	public partial class ArgumentsControlSRB2 : UserControl
	{
		#region ================== Native stuff

		[DllImport("user32.dll")]
		private static extern int SendMessage(IntPtr hWnd, Int32 wMsg, bool wParam, Int32 lParam);

		private const int WM_SETREDRAW = 11;

		#endregion

		#region ================== Variables

		private int action = -1;
		private ArgumentInfo[] arginfo;
		private ArgumentInfo[] stringarginfo;
		private Label[] labels;
		private ArgumentBox[] args;
		private Label[] stringlabels;
		private TextBox[] stringargs;

		#endregion

		#region ================== Constructor

		public ArgumentsControlSRB2()
		{
			InitializeComponent();

			Reset();

			labels = new Label[] { arg0label, arg1label, arg2label, arg3label, arg4label, arg5label, arg6label, arg7label, arg8label, arg9label };
			args = new ArgumentBox[] { arg0, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9 };
			stringlabels = new Label[] { stringarg0label, stringarg1label };
			stringargs = new TextBox[] { stringarg0, stringarg1 };
		}

		#endregion

		#region ================== Setup

		public void Reset()
		{
			if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
			{
			}
		}

		public void SetValue(Linedef l, bool first)
		{
			SetValue(l.Fields, l.Args, first);
		}

		internal void ClearValues()
		{
			foreach(ArgumentBox arg in args)
				if(!string.IsNullOrEmpty(arg.Text)) arg.ClearValue();
			foreach(TextBox arg in stringargs) arg.Clear();
		}

		public void SetValue(Thing t, bool first)
		{
			SetValue(t.Fields, t.Args, first);
		}

		private void SetValue(UniFields fields, int[] newargs, bool first)
		{
			for (int i = 0; i < args.Length; i++)
			{
				if (first)
					args[i].SetValue(newargs[i]);
				else
					if (!string.IsNullOrEmpty(args[i].Text) && newargs[i] != args[i].GetResult(int.MinValue)) args[i].ClearValue();
			}

			for (int i = 0; i < stringargs.Length; i++)
			{
				if (first)
					stringargs[i].Text = fields.GetValue("stringarg" + i, string.Empty);
				else
					if (fields.GetValue("stringarg" + i, string.Empty) != stringargs[i].Text) stringargs[i].Text = string.Empty;
			}
		}

		#endregion

		#region ================== Apply

		public void Apply(Linedef l, int step)
		{
			for (int i = 0; i < args.Length; i++)
				l.Args[i] = args[i].GetResult(l.Args[i], step);

			for (int i = 0; i < stringargs.Length; i++)
				if (!string.IsNullOrEmpty(stringargs[i].Text))
					l.Fields["stringarg" + i] = new UniValue(UniversalType.String, stringargs[i].Text);
		}

		public void Apply(Thing t, int step)
		{
			for (int i = 0; i < args.Length; i++)
				t.Args[i] = args[i].GetResult(t.Args[i], step);

			for (int i = 0; i < stringargs.Length; i++)
				if (!string.IsNullOrEmpty(stringargs[i].Text))
					t.Fields["stringarg" + i] = new UniValue(UniversalType.String, stringargs[i].Text);
		}

		#endregion

		#region ================== Update

		public void UpdateAction(int action, bool setuponly)
		{
			int showaction = General.Map.Config.LinedefActions.ContainsKey(action) ? action : 0;
			LinedefActionInfo info = General.Map.Config.LinedefActions[showaction];
			if(this.action == showaction && ReferenceEquals(arginfo, info.Args)) return;
			ArgumentInfo[] oldarginfo = arginfo;
			ArgumentInfo[] oldstringarginfo = stringarginfo;
			arginfo = info.Args;
			stringarginfo = info.StringArgs;

			BeginUpdate();
			try
			{
				for(int i = 0; i < args.Length; i++)
				{
					if(!ArgumentPresentationMatches(arginfo, oldarginfo, i))
						UpdateArgument(args[i], labels[i], arginfo[i], true);
					if(setuponly) continue;
					if(showaction == 0) args[i].SetValue(0);
					else if(!ArgumentInfoMatches(arginfo, oldarginfo, i)) args[i].SetDefaultValue();
				}
				for(int i = 0; i < stringargs.Length; i++)
				{
					if(!ArgumentPresentationMatches(stringarginfo, oldstringarginfo, i))
						UpdateStringArgument(stringargs[i], stringlabels[i], stringarginfo[i]);
					if(!setuponly && !ArgumentInfoMatches(stringarginfo, oldstringarginfo, i))
						stringargs[i].Text = string.Empty;
				}
				this.action = showaction;
			}
			finally { EndUpdate(); }
		}

		public void UpdateThingType(ThingTypeInfo info)
		{
			ArgumentInfo[] oldarginfo = (arginfo != null ? (ArgumentInfo[])arginfo.Clone() : null);
			ArgumentInfo[] oldstringarginfo = (stringarginfo != null ? (ArgumentInfo[])stringarginfo.Clone() : null);

			if (info != null)
			{
				arginfo = info.Args;
				stringarginfo = info.StringArgs;
			}
			else
			{
				arginfo = General.Map.Config.LinedefActions[0].Args;
				stringarginfo = General.Map.Config.LinedefActions[0].Args;
			}

			if (arginfo != null && oldarginfo != null && stringarginfo != null && oldstringarginfo != null && ArgumentInfosMatch(arginfo, oldarginfo) && ArgumentInfosMatch(stringarginfo, oldstringarginfo))
				return;

			this.BeginUpdate();

			for (int i = 0; i < args.Length; i++)
				UpdateArgument(args[i], labels[i], arginfo[i]);

			for (int i = 0; i < stringargs.Length; i++)
				UpdateStringArgument(stringargs[i], stringlabels[i], stringarginfo[i]);

			if (info != null)
			{
				for (int i = 0; i < args.Length; i++)
					if (!ArgumentInfoMatches(arginfo, oldarginfo, i))
						args[i].SetDefaultValue();
			}
			else
			{
				for (int i = 0; i < args.Length; i++)
					args[i].SetValue(0);
			}

			for (int i = 0; i < stringargs.Length; i++)
				if (!ArgumentInfoMatches(stringarginfo, oldstringarginfo, i))
					stringargs[i].Text = string.Empty;

			this.EndUpdate();
		}

		public void UpdateScriptControls()
		{
		}

		/// <summary>Sets an action argument only when its current value is zero.</summary>
		public bool SetArgumentIfEmpty(int index, int value)
		{
			if(index < 0 || index >= args.Length || value <= 0) return false;
			if(args[index].GetResult(0) != 0) return false;
			args[index].SetValue(value);
			return true;
		}

		internal ArgumentBox GetArgument(int index)
		{
			return args[index];
		}

		/// <summary>Sets one argument to an exact value, including zero.</summary>
		public bool SetArgument(int index, int value)
		{
			if(index < 0 || index >= args.Length) return false;
			if(!string.IsNullOrEmpty(args[index].Text) && !args[index].CheckIsRelative() && args[index].GetResult(0) == value) return false;
			args[index].SetValue(value);
			return true;
		}

		internal System.Collections.Generic.IEnumerable<int> GetEnteredTargetTags()
		{
			if(arginfo == null) yield break;
			for(int i = 0; i < args.Length; i++)
			{
				UniversalType type = (UniversalType)arginfo[i].Type;
				if(!arginfo[i].Used || args[i].CheckIsRelative() || (type != UniversalType.SectorTag
					&& type != UniversalType.LinedefTag && type != UniversalType.ThingTag)) continue;
				int tag = args[i].GetResult(0);
				if(tag > 0) yield return tag;
			}
		}

		/// <summary>
		/// Copies the linedef identification tag into the first sector-tag argument.
		/// SRB2 control-linedef actions conventionally use that argument as their target.
		/// </summary>
		public bool SetFirstSectorTagArgumentIfEmpty(int value)
		{
			if(arginfo == null || value <= 0) return false;
			for(int i = 0; i < arginfo.Length; i++)
			{
				if(arginfo[i].Used && arginfo[i].Type == (int)UniversalType.SectorTag)
					return SetArgumentIfEmpty(i, value);
			}
			return false;
		}

		/// <summary>Sets the first sector-tag argument to an exact value.</summary>
		public bool SetFirstSectorTagArgument(int value)
		{
			if(arginfo == null) return false;
			for(int i = 0; i < arginfo.Length; i++)
			{
				if(arginfo[i].Used && arginfo[i].Type == (int)UniversalType.SectorTag)
					return SetArgument(i, value);
			}
			return false;
		}

		/// <summary>Sets the first thing-tag argument to an exact value.</summary>
		public bool SetFirstThingTagArgument(int value)
		{
			if(arginfo == null) return false;
			for(int i = 0; i < arginfo.Length; i++)
			{
				if(arginfo[i].Used && arginfo[i].Type == (int)UniversalType.ThingTag)
					return SetArgument(i, value);
			}
			return false;
		}

		private void UpdateArgument(ArgumentBox arg, Label label, ArgumentInfo info, bool deferOptions = false)
		{
			label.Text = info.Title + ":";
			label.Enabled = info.Used;
			arg.ForeColor = (label.Enabled ? SystemColors.WindowText : SystemColors.GrayText);
			arg.Setup(info, deferOptions);

			UpdateToolTip(label, info);
		}
		private void UpdateStringArgument(TextBox arg, Label label, ArgumentInfo info)
		{
			label.Text = info.Title + ":";
			label.Enabled = info.Used;
			arg.ForeColor = (label.Enabled ? SystemColors.WindowText : SystemColors.GrayText);

			UpdateToolTip(label, info);
		}

		private void UpdateToolTip(Label label, ArgumentInfo info)
		{
			if (info.Used && !string.IsNullOrEmpty(info.ToolTip))
			{
				tooltip.SetToolTip(label, info.ToolTip);
				label.Font = new Font(label.Font, FontStyle.Underline);
				label.ForeColor = SystemColors.HotTrack;
			}
			else
			{
				tooltip.SetToolTip(label, null);
				label.Font = new Font(label.Font, FontStyle.Regular);
				label.ForeColor = SystemColors.WindowText;
			}
		}

		private static bool ArgumentInfosMatch(ArgumentInfo[] info1, ArgumentInfo[] info2)
		{
			if (info1.Length != info2.Length) return false;
			bool haveusedargs = false;

			for (int i = 0; i < info1.Length; i++)
			{
				if (info1[i].Used != info2[i].Used || info1[i].Type != info2[i].Type
					|| info1[i].Title.ToUpperInvariant() != info2[i].Title.ToUpperInvariant())
					return false;

				haveusedargs |= info1[i].Used;
			}

			return haveusedargs;
		}

		private static bool ArgumentInfoMatches(ArgumentInfo[] info1, ArgumentInfo[] info2, int i)
		{
			if (info1 == null || info2 == null) return false;
			return info1[i].Used == info2[i].Used && info1[i].Type == info2[i].Type
				&& string.Equals(info1[i].Title, info2[i].Title, StringComparison.OrdinalIgnoreCase);
		}

		private static bool ArgumentPresentationMatches(ArgumentInfo[] current, ArgumentInfo[] previous, int index)
		{
			if(!ArgumentInfoMatches(current, previous, index)) return false;
			var next = current[index];
			var old = previous[index];
			return next.Title == old.Title && next.ToolTip == old.ToolTip && Equals(next.DefaultValue, old.DefaultValue)
				&& (ReferenceEquals(next.Enum, old.Enum) || (next.Enum.Count == 0 && old.Enum.Count == 0))
				&& (ReferenceEquals(next.Flags, old.Flags) || (next.Flags.Count == 0 && old.Flags.Count == 0))
				&& (next.Type != (int)UniversalType.ThingTag
					|| (next.TargetTypes.SetEquals(old.TargetTypes) && next.TargetClasses.SetEquals(old.TargetClasses)));
		}

		#endregion

		#region ================== Redraw control

		private void BeginUpdate()
		{
			SendMessage(this.Parent.Handle, WM_SETREDRAW, false, 0);
		}

		private void EndUpdate()
		{
			SendMessage(this.Parent.Handle, WM_SETREDRAW, true, 0);
			this.Parent.Invalidate(true);
		}

		#endregion
	}
}
