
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
using System.Collections.Generic;
using System.Text;
using System.IO;
using CodeImp.DoomBuilder.IO;
using System.Collections;
using System.Reflection;
using System.Windows.Forms;

#endregion

namespace CodeImp.DoomBuilder.Actions
{
    public class ActionManager
    {
        #region ================== Constants

        private const string ACTIONS_RESOURCE = "Actions.cfg";

        #endregion

        #region ================== Variables

        private Dictionary<string, Action> actions;

        private SortedDictionary<string, string> categories;

        private int modifiers;
        private List<int> pressedkeys;

        private List<Action> activeactions;
        private Action currentaction;

        private bool exclusiverequested;

        private bool isdisposed;

        #endregion

        #region ================== Properties

        internal SortedDictionary<string, string> Categories { get { return categories; } }
        internal Action this[string action] { get { if (actions.ContainsKey(action)) return actions[action]; else throw new ArgumentException("There is no such action \"" + action + "\""); } }
        public bool IsDisposed { get { return isdisposed; } }
        internal bool ExclusiveRequested { get { return exclusiverequested; } }

        /// <summary>
        /// Current executing action. This returns Null when no action is invoked.
        /// </summary>
        public Action Current { get { return currentaction; } internal set { currentaction = value; } }

        #endregion

        #region ================== Constructor / Disposer

        internal ActionManager()
        {
            General.WriteLogLine("Starting action manager...");
            actions = new Dictionary<string, Action>();
            pressedkeys = new List<int>();
            activeactions = new List<Action>();
            categories = new SortedDictionary<string, string>();

            LoadActions(General.ThisAssembly);

            GC.SuppressFinalize(this);
        }

        internal void Dispose()
        {
            if (!isdisposed)
            {

                isdisposed = true;
            }
        }

        #endregion

        #region ================== Actions

        internal void LoadActions(Assembly asm)
        {
            AssemblyName asmname = asm.GetName();

            string[] resnames = asm.GetManifestResourceNames();
            foreach (string rn in resnames)
            {
                if (rn.EndsWith(ACTIONS_RESOURCE, StringComparison.OrdinalIgnoreCase))
                {
                    Stream actionsdata = asm.GetManifestResourceStream(rn);
                    StreamReader actionsreader = new StreamReader(actionsdata, Encoding.ASCII);

                    Configuration cfg = new Configuration();
                    cfg.InputConfiguration(actionsreader.ReadToEnd());
                    if (cfg.ErrorResult)
                    {
                        string errordesc = "Error in Actions configuration on line " + cfg.ErrorLine + ": " + cfg.ErrorDescription;
                        General.CancelAutoMapLoad();
                        General.ErrorLogger.Add(ErrorType.Error, "Unable to read Actions configuration from assembly " + Path.GetFileName(asm.Location));
                        General.WriteLogLine(errordesc);
                        General.ShowErrorMessage("Unable to read Actions configuration from assembly " + Path.GetFileName(asm.Location) + "!\n" + errordesc, MessageBoxButtons.OK);
                    }
                    else
                    {
                        IDictionary cats = cfg.ReadSetting("categories", new Hashtable());
                        foreach (DictionaryEntry c in cats)
                        {
                            if (!categories.ContainsKey(c.Key.ToString()))
                                categories.Add(c.Key.ToString(), c.Value.ToString());
                        }

                        foreach (DictionaryEntry a in cfg.Root)
                        {
                            string shortname = a.Key.ToString();
                            string name = asmname.Name.ToLowerInvariant() + "_" + shortname;
                            bool debugonly = cfg.ReadSetting(a.Key + ".debugonly", false);

                            if (shortname.ToLowerInvariant() != "categories")
                            {
                                if (General.DebugBuild || !debugonly)
                                {
                                    CreateAction(cfg, name, shortname);
                                }
                            }
                        }
                    }

                    actionsreader.Dispose();
                    break;
                }
            }
        }

        public void CreateAction(string name, string shortname, string title, string category, string description)
        {
            if(!actions.ContainsKey(name))
            {
                actions.Add(name, new Action(name, shortname, title, category, description));
            }
            else
            {
                General.ErrorLogger.Add(ErrorType.Warning, "Action \"" + name + "\" already exists. Action names must be unique.");
            }
        }

        private void CreateAction(Configuration cfg, string name, string shortname)
        {
            if (!actions.ContainsKey(name))
            {
                int key = General.Settings.ReadSetting("shortcuts." + name, -1);

                actions.Add(name, new Action(cfg, name, shortname, key));
            }
            else
            {
                General.ErrorLogger.Add(ErrorType.Warning, "Action \"" + name + "\" already exists. Action names must be unique.");
            }
        }

        public void DeleteAction(string name)
        {
            actions.Remove(name);
        }

        public void BindMethods(Type type)
        {
            BindMethods(null, type);
        }

        public void BindMethods(object obj)
        {
            BindMethods(obj, obj.GetType());
        }

        private void BindMethods(object obj, Type type)
        {
            if (obj == null)
                General.WriteLogLine("Binding static action methods for class " + type.Name + "...");
            else
                General.WriteLogLine("Binding action methods for " + type.Name + " object...");

            MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            int methodsCount = methods.Length;
            for (int i = 0; i < methodsCount; i++)
            {
                MethodInfo m = methods[i];
                ActionAttribute[] attrs = (ActionAttribute[])methods[i].GetCustomAttributes(typeof(BeginActionAttribute), true);

                int attrsCount = attrs.Length;
                for (int j = 0; j < attrsCount; j++)
                {
                    ActionAttribute a = attrs[j];

                    ActionDelegate del = (ActionDelegate)Delegate.CreateDelegate(typeof(ActionDelegate), obj, m);

                    string actionname = a.GetFullActionName(type.Assembly);

                    if (Exists(actionname))
                        actions[actionname].BindBegin(del);
                    else
                        throw new ArgumentException("Could not bind " + m.ReflectedType.Name + "." + m.Name + " to action \"" + actionname + "\", that action does not exist! Refer to, or edit Actions.cfg for all available application actions.");
                }

                attrs = (ActionAttribute[])m.GetCustomAttributes(typeof(EndActionAttribute), true);
                attrsCount = attrs.Length;
                for (int j = 0; j < attrsCount; j++)
                {
                    ActionAttribute a = attrs[j];

                    ActionDelegate del = (ActionDelegate)Delegate.CreateDelegate(typeof(ActionDelegate), obj, m);

                    string actionname = a.GetFullActionName(type.Assembly);

                    if (Exists(actionname))
                        actions[actionname].BindEnd(del);
                    else
                        throw new ArgumentException("Could not bind " + m.ReflectedType.Name + "." + m.Name + " to action \"" + actionname + "\", that action does not exist. Refer to, or edit Actions.cfg for all available application actions.");
                }
            }
        }

        public void BindBeginDelegate(string actionname, ActionDelegate d)
        {
            if (Exists(actionname))
                actions[actionname].BindBegin(d);
            else
                General.ErrorLogger.Add(ErrorType.Warning, "Could not bind delegate for " + d.Method.Name + " to action \"" + actionname + "\", that action does not exist. Refer to, or edit Actions.cfg for all available application actions.");
        }

        internal void BindBeginDelegate(Assembly asm, ActionDelegate d, BeginActionAttribute a)
        {
            BindBeginDelegate(a.GetFullActionName(asm), d);
        }

        internal void BindEndDelegate(Assembly asm, ActionDelegate d, EndActionAttribute a)
        {
            string actionname = a.GetFullActionName(asm);

            if (Exists(actionname))
                actions[actionname].BindEnd(d);
            else
                General.ErrorLogger.Add(ErrorType.Warning, "Could not bind delegate for " + d.Method.Name + " to action \"" + a.ActionName + "\" (" + actionname + "), that action does not exist. Refer to, or edit Actions.cfg for all available application actions.");
        }

        public void UnbindMethods(Type type)
        {
            UnbindMethods(null, type);
        }

        public void UnbindMethods(object obj)
        {
            UnbindMethods(obj, obj.GetType());
        }

        private void UnbindMethods(object obj, Type type)
        {
            if (obj == null)
                General.WriteLogLine("Unbinding static action methods for class " + type.Name + "...");
            else
                General.WriteLogLine("Unbinding action methods for " + type.Name + " object...");

            MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
            int methodsCount = methods.Length;
            for(int i = 0; i < methodsCount; i++)
            {
                MethodInfo m = methods[i];
                ActionAttribute[] attrs = (ActionAttribute[])m.GetCustomAttributes(typeof(BeginActionAttribute), true);

                int attrsCount = attrs.Length;
                for(int j = 0; j < attrsCount; j++)
                {
                    ActionAttribute a = attrs[j];
                    ActionDelegate del = (ActionDelegate)Delegate.CreateDelegate(typeof(ActionDelegate), obj, m);

                    string actionname = a.GetFullActionName(type.Assembly);

                    actions[actionname].UnbindBegin(del);
                }

                attrs = (ActionAttribute[])m.GetCustomAttributes(typeof(EndActionAttribute), true);

                attrsCount = attrs.Length;
                for (int j = 0; j < attrsCount; j++)
                {
                    ActionAttribute a = attrs[j];
                    ActionDelegate del = (ActionDelegate)Delegate.CreateDelegate(typeof(ActionDelegate), obj, m);

                    string actionname = a.GetFullActionName(type.Assembly);

                    actions[actionname].UnbindEnd(del);
                }
            }
        }

        internal void UnbindBeginDelegate(Assembly asm, ActionDelegate d, BeginActionAttribute a)
        {
            string actionname = a.GetFullActionName(asm);

            actions[actionname].UnbindBegin(d);
        }

        internal void UnbindEndDelegate(Assembly asm, ActionDelegate d, EndActionAttribute a)
        {
            string actionname = a.GetFullActionName(asm);

            actions[actionname].UnbindEnd(d);
        }

        public bool Exists(string action)
        {
            return actions.ContainsKey(action);
        }

        internal Action[] GetAllActions()
        {
            Action[] list = new Action[actions.Count];
            actions.Values.CopyTo(list, 0);
            return list;
        }

        public Action GetActionByName(string fullname)
        {
            return actions[fullname];
        }

        internal void SaveSettings()
        {
            foreach (KeyValuePair<string, Action> a in actions)
            {
                General.Settings.WriteSetting("shortcuts." + a.Key, a.Value.ShortcutKey);
            }
        }

        public bool InvokeAction(string actionname)
        {
            if (Exists(actionname))
            {
                actions[actionname].Invoke();
                return true;
            }
            return false;
        }

        #endregion

        #region ================== Shortcut Keys

        internal void ApplyDefaultShortcutKeys()
        {
            foreach (KeyValuePair<string, Action> a in actions)
            {
                if (a.Value.ShortcutKey == -1)
                {
                    bool keyused = false;
                    foreach (KeyValuePair<string, Action> d in actions)
                    {
                        if ((d.Value.ShortcutKey & a.Value.ShortcutMask) == (a.Value.DefaultShortcutKey & a.Value.ShortcutMask))
                        {
                            keyused = true;
                            break;
                        }
                    }

                    if (!keyused)
                    {
                        a.Value.SetShortcutKey(a.Value.DefaultShortcutKey);
                    }
                    else
                    {
                        a.Value.SetShortcutKey(0);
                    }
                }
            }
        }

        public bool CheckActionActive(Assembly asm, string actionname)
        {
            if (asm == null) asm = General.ThisAssembly;

            string fullname = asm.GetName().Name.ToLowerInvariant() + "_" + actionname;
            foreach (Action a in activeactions)
            {
                if (a.Name == fullname) return true;
            }

            return false;
        }

        internal void RemoveShortcutKeys()
        {
            foreach (KeyValuePair<string, Action> a in actions)
                a.Value.SetShortcutKey(0);
        }

        internal bool KeyPressed(int key)
        {
            int strippedkey = key & ~((int)Keys.Alt | (int)Keys.Shift | (int)Keys.Control);
            if ((strippedkey == (int)Keys.ShiftKey) || (strippedkey == (int)Keys.ControlKey) || (strippedkey == (int)Keys.Alt)) key = strippedkey;
            bool repeat = pressedkeys.Contains(strippedkey);

            if (!repeat) pressedkeys.Add(strippedkey);

			if (key == 0) {
				return false;
			}

            Action[] acts = GetActionsByKey(key);
            bool absorbed = acts.Length > 0;
            foreach (Action a in acts) if (!activeactions.Contains(a)) activeactions.Add(a);

            absorbed |= BeginActionByKey(key, repeat);

            return absorbed;
        }

		internal bool IsKeyPressed(int key)
		{
			int strippedkey = key & ~((int)Keys.Alt | (int)Keys.Shift | (int)Keys.Control);
			return pressedkeys.Contains(strippedkey);
		}

        internal bool KeyReleased(int key)
        {
            int strippedkey = key & ~((int)Keys.Alt | (int)Keys.Shift | (int)Keys.Control);

            if (pressedkeys.Contains(strippedkey)) pressedkeys.Remove(strippedkey);

            return EndActiveActions();
        }

        internal void ReleaseAllKeys()
        {
            pressedkeys.Clear();

            EndActiveActions();
        }

        internal void UpdateModifiers(int mods)
        {
            modifiers = mods;

            EndActiveActions();
        }

        internal bool BeginActionByKey(int key, bool repeated)
        {
            bool invoked = false;

            List<Action> boundactions = new List<Action>(actions.Count);
            foreach (KeyValuePair<string, Action> a in actions)
                if (a.Value.BeginBound) boundactions.Add(a.Value);

            foreach (Action a in boundactions)
            {
                if (a.KeyMatches(key))
                {
                    invoked = true;

                    if (a.Repeat || !repeated)
                    {
                        a.Begin();
                    }
                    else
                    {
                    }
                }
            }

            return invoked;
        }

        private bool EndActiveActions()
        {
            bool listchanged;
            bool actionsended = false;

            do
            {
                listchanged = false;
                for (int i = 0; i < activeactions.Count; i++)
                {
                    Action a = activeactions[i];

                    bool stillactive = false;
                    foreach (int k in pressedkeys)
                    {
                        if ((k == (int)Keys.ShiftKey) || (k == (int)Keys.ControlKey))
                            stillactive |= a.KeyMatches(k);
                        else
                            stillactive |= a.KeyMatches(k | modifiers);
                    }

                    if (!stillactive)
                    {
                        actionsended = true;
                        activeactions.RemoveAt(i);
                        listchanged = true;
                        a.End();
                        break;
                    }
                }
            }
            while (listchanged);

            return actionsended;
        }

        public string[] GetActionNamesByKey(int key)
        {
            List<string> actionnames = new List<string>();

            foreach (KeyValuePair<string, Action> a in actions)
            {
                if (a.Value.KeyMatches(key))
                {
                    actionnames.Add(a.Value.ShortName);
                }
            }

            return actionnames.ToArray();
        }

        public Action[] GetActionsByKey(int key)
        {
            List<Action> actionnames = new List<Action>();

            foreach (KeyValuePair<string, Action> a in actions)
            {
                if (a.Value.KeyMatches(key))
                {
                    actionnames.Add(a.Value);
                }
            }

            return actionnames.ToArray();
        }

        #endregion

        #region ================== Exclusive Invokation

        internal void ResetExclusiveRequest()
        {
            exclusiverequested = false;
        }

        /// <summary>
        /// This asks for exclusive invokation of the current BeginAction or EndAction.
        /// Returns true when successull, false when denied (already given to another caller)
        /// </summary>
        public bool RequestExclusiveInvokation()
        {
            if (exclusiverequested) return false;

            exclusiverequested = true;
            return true;
        }

        #endregion
    }
}
