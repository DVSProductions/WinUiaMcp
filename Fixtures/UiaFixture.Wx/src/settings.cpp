// Window "settings" (a main window whose tool bar and buttons open the Configuration dialog), the
// Configuration dialog itself (also window "big"), and the nested "New timer event" dialog.
#include "fixture.h"

#include <wx/notebook.h>
#include <wx/spinctrl.h>

#include <memory>

namespace
{
const wxString TimerPageName = "Trig. Recording / Snapshots";
const wxString PageNames[] = {"General", "Measure Area", "Temperature Profile", "Alarms", "Process Interface",
                              "Snapshots", "Text Export", "Recording", "Layout", "Extended"};

wxBitmap Blank()
{
    wxBitmap bmp(16, 16, 32);
    bmp.UseAlpha();
    {
        wxMemoryDC dc(bmp);
        dc.SetBackground(*wxWHITE_BRUSH);
        dc.Clear();
    }
    return bmp;
}

// ---------------------------------------------------------------------------- "New timer event"

class TimerEventDialog : public FxDialog
{
public:
    explicit TimerEventDialog(wxWindow* parent) : FxDialog(parent, "New timer event", wxSize(440, 240))
    {
        auto row = [this](const wxString& label, int top) { Fx(new wxStaticText(this, wxID_ANY, label, wxPoint(12, top + 4), wxSize(110, -1))); };
        const wxString events[] = {"Start recording", "Take a snapshot"};
        const wxString units[] = {"seconds", "minutes", "hours", "days", "weeks"};

        row("Event", 12);
        m_event = Named(new wxChoice(this, Id::eventCombo, wxPoint(130, 12), wxSize(200, -1), 2, events), "Event");
        m_event->SetSelection(0);
        row("Start time", 44);
        m_start = Named(new DateTimePicker(this, Id::startPicker, wxPoint(130, 44), wxSize(200, -1), wxDP_DROPDOWN, L"dd.MM.yyyy HH:mm:ss"), "Start time");
        const SYSTEMTIME now = NowSystemTime(), later = NowSystemTime(60);
        m_start->SetSystemTime(&now);
        row("End time", 76);
        m_end = Named(new DateTimePicker(this, Id::endPicker, wxPoint(130, 76), wxSize(200, -1), wxDP_DROPDOWN, L"dd.MM.yyyy HH:mm:ss"), "End time");
        m_end->SetSystemTime(&later);
        m_durationOn = Fx(new wxCheckBox(this, Id::durationCheck, "Recording duration", wxPoint(12, 108), wxSize(130, 24)));
        m_repeatOn = Fx(new wxCheckBox(this, Id::repeatCheck, "Repeat any", wxPoint(12, 140), wxSize(130, 24)));
        m_duration = Named(new wxSpinCtrl(this, Id::durationValue, "", wxPoint(150, 108), wxSize(80, -1), wxSP_ARROW_KEYS, 1, 100000, 10), "Duration");
        m_durationUnit = Named(new wxChoice(this, Id::durationUnit, wxPoint(240, 108), wxSize(100, -1), 4, units), "Duration unit");
        m_durationUnit->SetSelection(0);
        m_repeat = Named(new wxSpinCtrl(this, Id::repeatValue, "", wxPoint(150, 140), wxSize(80, -1), wxSP_ARROW_KEYS, 1, 100000, 1), "Repeat");
        m_repeatUnit = Named(new wxChoice(this, Id::repeatUnit, wxPoint(240, 140), wxSize(100, -1), 5, units), "Repeat unit");
        m_repeatUnit->SetSelection(3);

        auto* ok = Fx(new wxButton(this, Id::timerOk, "OK", wxPoint(240, 196), wxSize(90, -1)));
        auto* cancel = Fx(new wxButton(this, Id::timerCancel, "Cancel", wxPoint(340, 196), wxSize(90, -1)));
        ok->SetDefault();
        SetAffirmativeId(Id::timerOk);
        SetEscapeId(Id::timerCancel);
        ok->Bind(wxEVT_BUTTON, [this](wxCommandEvent&) { Accept(); });
        cancel->Bind(wxEVT_BUTTON, [this](wxCommandEvent&) { EndModal(wxID_CANCEL); });
    }

    wxString Summary;

private:
    wxChoice* m_event;
    DateTimePicker* m_start;
    DateTimePicker* m_end;
    wxCheckBox* m_durationOn;
    wxCheckBox* m_repeatOn;
    wxSpinCtrl* m_duration;
    wxChoice* m_durationUnit;
    wxSpinCtrl* m_repeat;
    wxChoice* m_repeatUnit;

    static long long Seconds(long long n, const wxString& unit)
    {
        if (unit == "seconds") return n;
        if (unit == "minutes") return n * 60;
        if (unit == "hours") return n * 3600;
        if (unit == "days") return n * 86400;
        return n * 7 * 86400;
    }

    static long long ToSeconds(const SYSTEMTIME& st)
    {
        FILETIME ft;
        ::SystemTimeToFileTime(&st, &ft);
        ULARGE_INTEGER u;
        u.LowPart = ft.dwLowDateTime;
        u.HighPart = ft.dwHighDateTime;
        return static_cast<long long>(u.QuadPart / 10000000ULL);
    }

    void Accept()
    {
        SYSTEMTIME start{}, end{};
        m_start->GetSystemTime(start);
        m_end->GetSystemTime(end);
        const long long window = ToSeconds(end) - ToSeconds(start);
        if (m_repeatOn->GetValue() && Seconds(m_repeat->GetValue(), m_repeatUnit->GetStringSelection()) > window)
        {
            // The dialog's only check, with its message unchanged.
            wxMessageBox("Estimated EventTime > Timespan EndTime - StartTime ! Check Repeat Setting", "Timer event", wxOK | wxICON_WARNING, this);
            return;
        }
        Summary = m_event->GetStringSelection() + "; " + LogDateTime(start) + " to " + LogDateTime(end) +
                  "; duration " + (m_durationOn->GetValue() ? wxString::Format("%d ", m_duration->GetValue()) + m_durationUnit->GetStringSelection() : wxString("none")) +
                  "; repeat " + (m_repeatOn->GetValue() ? wxString::Format("%d ", m_repeat->GetValue()) + m_repeatUnit->GetStringSelection() : wxString("none"));
        EndModal(wxID_OK);
    }
};
}

// ---------------------------------------------------------------------------- the Configuration content

class SettingsContent
{
public:
    // Builds the notebook and the OK/Cancel row on host; close(true) is OK, close(false) Cancel.
    SettingsContent(wxWindow* host, bool standalone, std::function<void(bool)> close) : m_close(std::move(close))
    {
        auto* sizer = new wxBoxSizer(wxVERTICAL);
        m_tabs = NewNotebook(host, Id::settingsTabs, wxNB_MULTILINE);
        const int pageCount = std::max(1, g_opt.tabs);
        const int timerIndex = std::min(10, pageCount - 1);
        for (int p = 0; p < pageCount; p++)
        {
            const wxString title = p == timerIndex ? TimerPageName : p < 10 ? PageNames[p] : "Page " + TwoDigits(p + 1);
            wxWindow* page = p == timerIndex ? TimerPage(p) : GenericPage(p, title, standalone && p == 0);
            m_tabs->AddPage(page, title);
        }
        sizer->Add(m_tabs, 1, wxEXPAND);

        auto* buttons = new wxBoxSizer(wxHORIZONTAL);
        buttons->AddStretchSpacer();
        m_ok = Fx(new wxButton(host, Id::okButton, "OK", wxDefaultPosition, wxSize(90, -1)));
        m_cancel = Fx(new wxButton(host, Id::cancelButton, "Cancel", wxDefaultPosition, wxSize(90, -1)));
        buttons->Add(m_ok, 0, wxALL, 8);
        buttons->Add(m_cancel, 0, wxTOP | wxBOTTOM | wxRIGHT, 8);
        sizer->Add(buttons, 0, wxEXPAND);
        host->SetSizer(sizer);

        m_ok->Bind(wxEVT_BUTTON, [this](wxCommandEvent&)
        {
            wxArrayString events = m_events->GetStrings();
            Log("settings-ok events=" + wxJoin(events, '|', 0));
            Log("settings-values " + FirstPageValues());
            m_close(true);
        });
        m_cancel->Bind(wxEVT_BUTTON, [this](wxCommandEvent&)
        {
            Log("settings-cancel");
            m_close(false);
        });
    }

    wxButton* Ok() const { return m_ok; }

private:
    struct Control
    {
        wxWindow* window;
        int kind;
        wxString id;
    };

    std::function<void(bool)> m_close;
    wxNotebook* m_tabs;
    wxListBox* m_events = nullptr;
    wxButton* m_ok;
    wxButton* m_cancel;
    std::vector<Control> m_firstPage;

    wxWindow* GenericPage(int p, const wxString& title, bool faults)
    {
        auto* page = new wxScrolledWindow(m_tabs, Id::Page(p));
        page->SetScrollRate(0, 10);
        page->SetLabel(title);
        static const wxString kinds[] = {"Option", "Mode", "Value", "Name", "Time", "Action"};
        const wxString modes[] = {"Mode A", "Mode B", "Mode C", "Mode D", "Mode E"};
        for (int r = 0; r < g_opt.perTab; r++)
        {
            const int top = 12 + r * 32;
            const int kind = r % 6;
            const wxString labelText = kinds[kind] + wxString::Format(" %d", r + 1);
            const wxString id = "p" + TwoDigits(p) + "r" + TwoDigits(r);
            const wxString name = labelText + " (" + title + ")";
            Fx(new wxStaticText(page, Id::RowLabel(p, r), labelText, wxPoint(12, top + 4), wxSize(120, -1)));
            const int cid = Id::RowControl(p, r);
            const wxPoint at(140, top);
            wxWindow* c;
            switch (kind)
            {
                case 0:
                    c = new wxCheckBox(page, cid, "Enable " + labelText.Lower(), at, wxSize(220, -1));
                    break;
                case 1:
                {
                    auto* choice = new wxChoice(page, cid, at, wxSize(200, -1), 5, modes);
                    choice->SetSelection(0);
                    c = choice;
                    break;
                }
                case 2:
                    c = new wxSpinCtrl(page, cid, "", at, wxSize(100, -1), wxSP_ARROW_KEYS, 0, 10000, r);
                    break;
                case 3:
                    c = new wxTextCtrl(page, cid, wxString::Format("Text %d", r + 1), at, wxSize(200, -1));
                    break;
                case 4:
                {
                    auto* picker = new DateTimePicker(page, cid, at, wxSize(200, -1), wxDP_DROPDOWN, L"dd.MM.yyyy HH:mm:ss");
                    const SYSTEMTIME now = NowSystemTime();
                    picker->SetSystemTime(&now);
                    c = picker;
                    break;
                }
                default:
                {
                    auto* b = new wxButton(page, cid, wxString::Format("Apply %d", r + 1), at, wxSize(120, -1));
                    b->Bind(wxEVT_BUTTON, [id](wxCommandEvent&) { Log("apply " + id); });
                    c = b;
                    break;
                }
            }
            Named(c, name);
            if (p == 0) m_firstPage.push_back({c, kind, id + "control"});
        }
        int height = 12 + g_opt.perTab * 32;
        if (faults)
        {
            AddFaultControls(page, 20 + g_opt.perTab * 32);
            height += 40;
        }
        page->SetVirtualSize(700, height + 12);
        return page;
    }

    wxWindow* TimerPage(int p)
    {
        auto* page = new wxPanel(m_tabs, Id::Page(p));
        page->SetLabel(TimerPageName);
        Fx(new wxStaticText(page, Id::timerTitle, "Time controlled recording / snapshotting events", wxPoint(12, 12), wxSize(400, -1)));
        m_events = Named(new wxListBox(page, Id::timerEvents, wxPoint(12, 40), wxSize(500, 200)), "Timer events");
        auto* add = Fx(new wxButton(page, Id::addEvent, "Add", wxPoint(530, 40), wxSize(100, -1)));
        auto* remove = Fx(new wxButton(page, Id::removeEvent, "Remove", wxPoint(530, 76), wxSize(100, -1)));
        auto* removeAll = Fx(new wxButton(page, Id::removeAllEvents, "Remove all", wxPoint(530, 112), wxSize(100, -1)));
        add->Bind(wxEVT_BUTTON, [this, page](wxCommandEvent&)
        {
            TimerEventDialog d(wxGetTopLevelParent(page));
            d.CenterOnParent();
            Log("timer-dialog-open");
            if (d.ShowModal() == wxID_OK)
            {
                m_events->Append(d.Summary);
                Log("timer-ok " + d.Summary);
            }
            else Log("timer-cancel");
        });
        remove->Bind(wxEVT_BUTTON, [this](wxCommandEvent&)
        {
            const int sel = m_events->GetSelection();
            if (sel != wxNOT_FOUND) m_events->Delete(sel);
        });
        removeAll->Bind(wxEVT_BUTTON, [this](wxCommandEvent&) { m_events->Clear(); });
        return page;
    }

    // "id=value" of the first page's controls, so a test can check what an action changed in the app.
    wxString FirstPageValues() const
    {
        wxArrayString parts;
        for (const auto& c : m_firstPage)
        {
            wxString v;
            switch (c.kind)
            {
                case 0: v = static_cast<wxCheckBox*>(c.window)->GetValue() ? "on" : "off"; break;
                case 1: v = static_cast<wxChoice*>(c.window)->GetStringSelection(); break;
                case 2: v = wxString::Format("%d", static_cast<wxSpinCtrl*>(c.window)->GetValue()); break;
                case 3: v = static_cast<wxTextCtrl*>(c.window)->GetValue(); break;
                case 4: v = static_cast<DateTimePicker*>(c.window)->LogValue(); break;
                default: continue;
            }
            parts.Add(c.id + "=" + v);
        }
        return wxJoin(parts, ';', 0);
    }
};

namespace
{
class SettingsDialog : public FxDialog
{
public:
    explicit SettingsDialog(wxWindow* parent)
        : FxDialog(parent, "Configuration", wxSize(760, 560)),
          m_content(this, false, [this](bool ok) { EndModal(ok ? wxID_OK : wxID_CANCEL); })
    {
        m_content.Ok()->SetDefault();
        SetAffirmativeId(Id::okButton);
        SetEscapeId(Id::cancelButton);
        SetClientSize(760, 560);
        Layout();
    }

private:
    SettingsContent m_content;
};

class SettingsFrame : public wxFrame
{
public:
    SettingsFrame() : wxFrame(nullptr, wxID_ANY, wxString::Format("UIA Fixture: settings (%s)", FrameworkKey()), wxPoint(60, 60))
    {
        // The native tool bar (ToolbarWindow32) with one text button.
        auto* tools = CreateToolBar(wxTB_HORIZONTAL | wxTB_FLAT | wxTB_TEXT | wxTB_HORZ_LAYOUT, Id::mainToolbar);
        tools->AddTool(Id::configButton, "Configuration", Blank(), "Configuration");
        tools->Realize();
        Bind(wxEVT_TOOL, [this](wxCommandEvent&) { OpenSettings("toolbar"); }, Id::configButton);

        auto* panel = new wxPanel(this);
        auto* open = Fx(new wxButton(panel, Id::openSettings, "Open settings", wxPoint(20, 20), wxSize(160, -1)));
        open->Bind(wxEVT_BUTTON, [this](wxCommandEvent&) { OpenSettings("button"); });
        auto* later = Fx(new wxButton(panel, Id::openSettingsLater, "Open settings later", wxPoint(200, 20), wxSize(160, -1)));
        later->Bind(wxEVT_BUTTON, [this](wxCommandEvent&) { After(300, [this] { OpenSettings("later"); }); });
        auto* freeze = Fx(new wxButton(panel, Id::freezeButton, "Freeze UI 15 s", wxPoint(380, 20), wxSize(160, -1)));
        freeze->Bind(wxEVT_BUTTON, [](wxCommandEvent&)
        {
            Log("freeze-start");
            ::Sleep(15000);
            Log("freeze-end");
        });
        m_status = Fx(new wxStaticText(panel, Id::statusLabel, "Ready", wxPoint(20, 60), wxSize(560, -1)));
        AddFaultControls(panel, 100);
        SetClientSize(640, 400);

        if (g_opt.autoOpenMs >= 0) After(std::max(1, g_opt.autoOpenMs), [this] { OpenSettings("auto"); });
    }

private:
    wxStaticText* m_status;

    void OpenSettings(const wxString& how)
    {
        SettingsDialog d(this);
        d.CenterOnParent();
        Log("settings-open " + how);
        const wxString r = d.ShowModal() == wxID_OK ? "OK" : "Cancel";
        m_status->SetLabel("Settings closed: " + r);
        Log("settings-closed " + r);
    }
};

class BigFrame : public wxFrame
{
public:
    BigFrame() : wxFrame(nullptr, wxID_ANY, wxString::Format("UIA Fixture: big (%s)", FrameworkKey()), wxPoint(60, 60))
    {
        auto* panel = new wxPanel(this);
        m_content = std::make_unique<SettingsContent>(panel, true, [this](bool) { Close(); });
        SetClientSize(760, 560);
    }

private:
    std::unique_ptr<SettingsContent> m_content;
};
}

wxFrame* CreateSettingsFrame() { return new SettingsFrame(); }
wxFrame* CreateBigFrame() { return new BigFrame(); }
