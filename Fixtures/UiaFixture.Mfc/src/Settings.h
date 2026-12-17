// The "settings" and "big" windows: a settings dialog of the kind line-of-business apps have (an MFC property sheet)
// and the "New timer event" dialog nested in it.
#pragma once
#include "Ui.h"
#include "resource.h"

class CConfigSheet;

/// One page of the Configuration sheet: --per-tab rows of labelled controls, or the timer events.
class CConfigPage : public THandlers<CMFCPropertyPage>
{
public:
    CConfigPage(CConfigSheet* sheet, int index, const CString& title, bool timerPage);

    /// "id=value;..." of the page's value controls (labels and buttons left out).
    CString Values() const;
    /// The timer events list (the timer page only).
    CListBox* events = nullptr;

protected:
    BOOL OnInitDialog() override;

private:
    void BuildRows();
    void BuildTimer();

    enum class Kind { Check, Combo, Spin, Text, Picker };
    struct ValueControl
    {
        CString id;
        Kind kind;
        CWnd* wnd;
    };
    std::vector<ValueControl> m_values;
    CConfigSheet* m_sheet;
    int m_index;
    CString m_title;
    bool m_timer;
};

/// The Configuration dialog: a property sheet (Win32 tab control) with --tabs pages, all created up
/// front, and OK and Cancel. Modal over the settings window, or the main window itself in "big".
class CConfigSheet : public CMFCPropertySheet
{
public:
    CConfigSheet(bool standalone, CWnd* parent);
    ~CConfigSheet() override;

    /// Creates the sheet as a hidden modeless main window ("big").
    BOOL CreateStandalone();

    const bool standalone;
    CConfigPage* timerPage = nullptr;

protected:
    BOOL OnInitDialog() override;
    BOOL OnCommand(WPARAM wParam, LPARAM lParam) override;
    LRESULT WindowProc(UINT msg, WPARAM wParam, LPARAM lParam) override;
    void PostNcDestroy() override;

private:
    std::vector<std::unique_ptr<CConfigPage>> m_pages;
};

/// A "New timer event" dialog: event kind, start and end, duration, repeat.
class CTimerEventDialog : public THandlers<CDialogEx>
{
public:
    explicit CTimerEventDialog(CWnd* parent);
    CString summary;

protected:
    BOOL OnInitDialog() override;
    void OnOK() override;

private:
    CComboBox* m_event = nullptr;
    CDateTimeCtrl* m_start = nullptr;
    CDateTimeCtrl* m_end = nullptr;
    CButton* m_durationOn = nullptr;
    CEdit* m_duration = nullptr;
    CComboBox* m_durationUnit = nullptr;
    CButton* m_repeatOn = nullptr;
    CEdit* m_repeat = nullptr;
    CComboBox* m_repeatUnit = nullptr;
};
