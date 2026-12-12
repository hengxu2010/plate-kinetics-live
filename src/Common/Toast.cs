// Windows' own notifications (toasts, in the notification centre) for the tray, with a button. A program that is not a
// Store app needs two things in the user's registry, which the tray writes at its start (HKCU, no administrator):
//   Software\Classes\AppUserModelId\hx_mao.<name>         the sender's name in the notification, and its picture
//                                                          (IconUri: the program's icon as a PNG beside it)
//   Software\Classes\<scheme>                              the address the notification and its button open: "<exe>
//                                                          --activate <scheme>:open?..." (Notifications.cs: Activation)
// The toast is made through Windows' runtime (combase.dll: RoActivateInstance, RoGetActivationFactory) by the slots of
// its interfaces, nothing else needed; anything that fails says false, and the tray shows its balloon instead. The
// uninstaller removes both keys (for every user whose registry is loaded): Remove.
// Pure ASCII source.
using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SAAControl
{
    public static class Toast
    {
        /// <summary>The sender of the program's notifications ("hx_mao.PlateKineticsLive").</summary>
        public static string AppId(string appName) => InstallShared.NotifyAppId(appName);

        /// <summary>Writes the sender and the address scheme for this user (HKCU). False when it could not.</summary>
        public static bool Register(string appName, string exe) => Register(Registry.CurrentUser, appName, exe);

        /// <summary>Register into a user's registry (root: HKCU; tests give another key). The sender's picture (IconUri) is
        /// the program's icon as a PNG beside it (FileIcon.WriteAppPng), written again at every start so that a moved
        /// portable folder stays right; none there: Windows' own.</summary>
        public static bool Register(RegistryKey root, string appName, string exe)
        {
            try
            {
                using (RegistryKey sender = root.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppId(appName)))
                {
                    sender.SetValue("DisplayName", InstallShared.DisplayName(appName));
                    string picture = FileIcon.WriteAppPng(exe);
                    if (picture != null) sender.SetValue("IconUri", picture);
                    else sender.DeleteValue("IconUri", false);
                }
                string scheme = Activation.Scheme(appName);
                using (RegistryKey key = root.CreateSubKey(@"Software\Classes\" + scheme))
                {
                    key.SetValue("", "URL:" + InstallShared.DisplayName(appName));
                    key.SetValue("URL Protocol", "");
                    using (RegistryKey icon = key.CreateSubKey("DefaultIcon")) icon.SetValue("", "\"" + exe + "\",0");
                    using (RegistryKey command = key.CreateSubKey(@"shell\open\command"))
                        command.SetValue("", "\"" + exe + "\" " + Activation.Option + " \"%1\"");
                }
                return true;
            }
            catch (Exception error)
            {
                Log.Warning("the notifications could not be registered for this user (" + error.Message + "): the tray's balloons are used");
                return false;
            }
        }

        /// <summary>Removes the sender and the address scheme from a user's registry (root: a user's hive). True when
        /// anything was there.</summary>
        public static bool Remove(RegistryKey root, string appName) => InstallShared.RemoveUserKeys(root, appName);

        /// <summary>Shows a toast (ToastXml.Build). False when Windows would not: then the caller shows its balloon.</summary>
        public static bool Show(string appName, string xml) => Make(appName, xml, true);

        /// <summary>Everything Show does but showing it: whether Windows' runtime takes the program's toasts here (the tests).</summary>
        public static bool Works(string appName, string xml) => Make(appName, xml, false);

        static bool Make(string appName, string xml, bool show)
        {
            IntPtr documentInspectable = IntPtr.Zero, documentIo = IntPtr.Zero, document = IntPtr.Zero, factory = IntPtr.Zero,
                   toast = IntPtr.Zero, manager = IntPtr.Zero, notifier = IntPtr.Zero;
            try
            {
                using (var name = new HString("Windows.Data.Xml.Dom.XmlDocument"))
                    Check(RoActivateInstance(name.Handle, out documentInspectable), "XmlDocument");
                Guid xmlIo = new Guid("6CD0E74E-EE65-4489-9EBF-CA43E87BA637"), xmlDocument = new Guid("F7F3A506-1E87-42D6-BCFB-B8C809FA5494");
                Check(Marshal.QueryInterface(documentInspectable, ref xmlIo, out documentIo), "IXmlDocumentIO");
                using (var text = new HString(xml))
                    Check(Slot<LoadXmlCall>(documentIo, 6)(documentIo, text.Handle), "LoadXml");
                Check(Marshal.QueryInterface(documentInspectable, ref xmlDocument, out document), "IXmlDocument");
                Guid toastFactory = new Guid("04124B20-82C6-4229-B109-FD9ED4662B53");
                using (var name = new HString("Windows.UI.Notifications.ToastNotification"))
                    Check(RoGetActivationFactory(name.Handle, ref toastFactory, out factory), "ToastNotification");
                Check(Slot<CreateCall>(factory, 6)(factory, document, out toast), "CreateToastNotification");
                Guid managerStatics = new Guid("50AC103F-D235-4598-BBEF-98FE4D1A3AD4");
                using (var name = new HString("Windows.UI.Notifications.ToastNotificationManager"))
                    Check(RoGetActivationFactory(name.Handle, ref managerStatics, out manager), "ToastNotificationManager");
                using (var id = new HString(AppId(appName)))
                    Check(Slot<NotifierCall>(manager, 7)(manager, id.Handle, out notifier), "CreateToastNotifierWithId");
                if (show) Check(Slot<ShowCall>(notifier, 6)(notifier, toast), "Show");
                return true;
            }
            catch (Exception error)
            {
                if (show) Log.Warning("a Windows notification could not be shown (" + error.Message + "): the tray's balloon is used");
                return false;
            }
            finally
            {
                foreach (IntPtr p in new[] { notifier, manager, toast, factory, document, documentIo, documentInspectable })
                    if (p != IntPtr.Zero) Marshal.Release(p);
            }
        }

        static void Check(int result, string step)
        {
            if (result < 0) throw new COMException(step + " failed (0x" + result.ToString("X8") + ")", result);
        }

        /// <summary>The method in a slot of an interface's table (0-2 IUnknown, 3-5 IInspectable, 6 on: its own).</summary>
        static T Slot<T>(IntPtr instance, int slot) where T : class
        {
            IntPtr table = Marshal.ReadIntPtr(instance);
            return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, slot * IntPtr.Size), typeof(T)) as T;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int LoadXmlCall(IntPtr self, IntPtr xml);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int CreateCall(IntPtr self, IntPtr content, out IntPtr toast);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int NotifierCall(IntPtr self, IntPtr id, out IntPtr notifier);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int ShowCall(IntPtr self, IntPtr toast);

        sealed class HString : IDisposable
        {
            public readonly IntPtr Handle;
            public HString(string text) { Check(WindowsCreateString(text, text.Length, out Handle), "WindowsCreateString"); }
            public void Dispose() { if (Handle != IntPtr.Zero) WindowsDeleteString(Handle); }
        }

        [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string text, int length, out IntPtr hstring);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr hstring);
        [DllImport("combase.dll")] static extern int RoActivateInstance(IntPtr classId, out IntPtr instance);
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr classId, ref Guid iid, out IntPtr factory);
    }
}
