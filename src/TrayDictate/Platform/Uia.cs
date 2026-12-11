using System.Runtime.InteropServices;

namespace TrayDictate.Platform;

/// <summary>
/// The few UI Automation calls pane lookup needs, straight over COM. The managed wrapper
/// (System.Windows.Automation) drags in all of WPF, about 23 MB of the exe.
/// Interfaces declare vtable slots in header order; unused slots are placeholders.
/// </summary>
static class Uia
{
    const int UIA_TextPatternId = 10014;

    /// <summary>Visible text of the focused Windows Terminal pane, or null if focus isn't in one.</summary>
    public static string? FocusedTerminalText()
    {
        var automation = (IUIAutomation)new CUIAutomation();
        try
        {
            automation.GetFocusedElement(out var element);
            automation.get_ControlViewWalker(out var walker);
            while (element != null && element.get_CurrentClassName() != "TermControl")
            {
                walker.GetParentElement(element, out var parent);
                element = parent;
            }
            if (element == null) return null;

            element.GetCurrentPattern(UIA_TextPatternId, out var patternObject);
            if (patternObject is not IUIAutomationTextPattern pattern) return null;
            pattern.GetVisibleRanges(out var ranges);
            var parts = new List<string>();
            for (var i = 0; i < ranges.get_Length(); i++)
                parts.Add(ranges.GetElement(i).GetText(-1));
            return string.Join("\n", parts);
        }
        catch (COMException) { return null; }
    }

    [ComImport, Guid("ff48dba4-60ef-4201-aa87-54103eef594e")]
    class CUIAutomation;

    [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomation
    {
        void CompareElements();
        void CompareRuntimeIds();
        void GetRootElement();
        void ElementFromHandle();
        void ElementFromPoint();
        void GetFocusedElement(out IUIAutomationElement element);
        void GetRootElementBuildCache();
        void ElementFromHandleBuildCache();
        void ElementFromPointBuildCache();
        void GetFocusedElementBuildCache();
        void CreateTreeWalker();
        void get_ControlViewWalker(out IUIAutomationTreeWalker walker);
    }

    [ComImport, Guid("4042c624-389c-4afc-a630-9df854a541fc"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationTreeWalker
    {
        [PreserveSig] int GetParentElement(IUIAutomationElement element, out IUIAutomationElement? parent);
    }

    [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationElement
    {
        void SetFocus();
        void GetRuntimeId();
        void FindFirst();
        void FindAll();
        void FindFirstBuildCache();
        void FindAllBuildCache();
        void BuildUpdatedCache();
        void GetCurrentPropertyValue();
        void GetCurrentPropertyValueEx();
        void GetCachedPropertyValue();
        void GetCachedPropertyValueEx();
        void GetCurrentPatternAs();
        void GetCachedPatternAs();
        void GetCurrentPattern(int patternId, [MarshalAs(UnmanagedType.IUnknown)] out object? pattern);
        void GetCachedPattern();
        void GetCachedParent();
        void GetCachedChildren();
        void get_CurrentProcessId();
        void get_CurrentControlType();
        void get_CurrentLocalizedControlType();
        void get_CurrentName();
        void get_CurrentAcceleratorKey();
        void get_CurrentAccessKey();
        void get_CurrentHasKeyboardFocus();
        void get_CurrentIsKeyboardFocusable();
        void get_CurrentIsEnabled();
        void get_CurrentAutomationId();
        [return: MarshalAs(UnmanagedType.BStr)] string get_CurrentClassName();
    }

    [ComImport, Guid("32eba289-3583-42c9-9c59-3b6d9a1e9b6a"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationTextPattern
    {
        void RangeFromPoint();
        void RangeFromChild();
        void GetSelection();
        void GetVisibleRanges(out IUIAutomationTextRangeArray ranges);
    }

    [ComImport, Guid("ce4ae76a-e717-4c98-81ea-47371d028eb6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationTextRangeArray
    {
        int get_Length();
        IUIAutomationTextRange GetElement(int index);
    }

    [ComImport, Guid("a543cc6a-f4ae-494b-8239-c814481187a8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IUIAutomationTextRange
    {
        void Clone();
        void Compare();
        void CompareEndpoints();
        void ExpandToEnclosingUnit();
        void FindAttribute();
        void FindText();
        void GetAttributeValue();
        void GetBoundingRectangles();
        void GetEnclosingElement();
        [return: MarshalAs(UnmanagedType.BStr)] string GetText(int maxLength);
    }
}
