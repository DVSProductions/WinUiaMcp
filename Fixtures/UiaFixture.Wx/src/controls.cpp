// Window "controls": every kind of element, one notebook page per family, with a menu bar, an AUI
// tool bar and a status bar. Every change of a value logs "changed <id>=<value>".
#include "fixture.h"

#include <wx/aui/auibar.h>
#include <wx/calctrl.h>
#include <wx/colordlg.h>
#include <wx/dataview.h>
#include <wx/fontdlg.h>
#include <wx/grid.h>
#include <wx/hyperlink.h>
#include <wx/imaglist.h>
#include <wx/listctrl.h>
#include <wx/mdi.h>
#include <wx/notebook.h>
#include <wx/propgrid/advprops.h>
#include <wx/propgrid/propgrid.h>
#include <wx/renderer.h>
#include <wx/richtext/richtextctrl.h>
#include <wx/spinbutt.h>
#include <wx/spinctrl.h>
#include <wx/treelist.h>
#include <wx/vlbox.h>

#include <algorithm>
#include <map>
#include <memory>

namespace
{
const SYSTEMTIME Start = MakeSystemTime(2026, 6, 15, 8, 30, 0);

// A page of the notebook: scrolls, and its window text is its title (UIA names the pane by it).
wxScrolledWindow* NewPage(wxNotebook* nb, int id, const wxString& title)
{
    auto* page = new wxScrolledWindow(nb, id);
    page->SetScrollRate(0, 10);
    page->SetLabel(title);
    return page;
}

// Rows of "label, control" down a page; a named control gets the label as its accessible name.
struct Rows
{
    wxWindow* page;
    int top = 12;

    void Label(const wxString& text) { new wxStaticText(page, wxID_ANY, text, wxPoint(12, top + 4), wxSize(150, -1)); }

    template <class T> T* Place(T* c, int width, int height, const wxString& name)
    {
        const int h = height > 0 ? height : c->GetBestSize().y;
        c->SetSize(170, top, width, h);
        if (!name.empty()) Named(c, name);
        top += std::max(h, 24) + 8;
        return c;
    }

    // Creates the label first, so a control without a name of its own follows its label.
    template <class F> auto Row(const wxString& label, F make, int width = 260, int height = 0, bool named = true)
    {
        Label(label);
        return Place(make(page), width, height, named ? label : wxString());
    }

    void Finish() { static_cast<wxScrolledWindow*>(page)->SetVirtualSize(1000, top + 12); }
};

wxString Join(const wxArrayString& parts) { return wxJoin(parts, '|', 0); }

// ---------------------------------------------------------------------------- odd controls

// The nearest wx has to a masked text box ("00.00.0000"): typed characters are digits only, the
// dots come by themselves, at most 10 characters.
class MaskedDate : public wxTextCtrl
{
public:
    MaskedDate(wxWindow* parent, int id, const wxString& value) : wxTextCtrl(parent, id, value)
    {
        SetMaxLength(10);
        Bind(wxEVT_CHAR, &MaskedDate::OnChar, this);
    }

private:
    void OnChar(wxKeyEvent& e)
    {
        const int c = e.GetUnicodeKey();
        if (c == WXK_NONE || c < 32 || c == WXK_DELETE)
        {
            e.Skip();
            return;
        }
        if (c < '0' || c > '9') return;
        long from, to;
        GetSelection(&from, &to);
        wxString digit(static_cast<wxChar>(c));
        if (from == 2 || from == 5) digit = "." + digit;
        Replace(from, std::max(to, from + static_cast<long>(digit.length())), digit);
    }
};

// A list that draws its items itself (wxVListBox, generic): Red, Green, Blue.
class OwnerDrawnList : public wxVListBox
{
public:
    OwnerDrawnList(wxWindow* parent, int id) : wxVListBox(parent, id, wxDefaultPosition, wxDefaultSize, wxBORDER_THEME)
    {
        SetItemCount(Items.size());
    }

    static inline const std::vector<wxString> Items = {"Red", "Green", "Blue"};

protected:
    void OnDrawItem(wxDC& dc, const wxRect& rect, size_t n) const override
    {
        dc.SetTextForeground(wxSystemSettings::GetColour(IsSelected(n) ? wxSYS_COLOUR_HIGHLIGHTTEXT : wxSYS_COLOUR_LISTBOXTEXT));
        dc.DrawText(Items[n], rect.x + 4, rect.y + 2);
    }
    wxCoord OnMeasureItem(size_t) const override { return 20; }
};

// Three buttons painted on one window, with no accessibility of their own.
class PaintedButtons : public wxWindow
{
public:
    PaintedButtons(wxWindow* parent, int id) : wxWindow(parent, id, wxDefaultPosition, wxDefaultSize, wxFULL_REPAINT_ON_RESIZE)
    {
        Bind(wxEVT_PAINT, &PaintedButtons::OnPaint, this);
        Bind(wxEVT_LEFT_UP, &PaintedButtons::OnUp, this);
    }

private:
    static inline const wxString Labels[3] = {"One", "Two", "Three"};

    wxRect Box(int i) const
    {
        const wxSize s = GetClientSize();
        return wxRect(i * (s.x / 3) + 2, 2, s.x / 3 - 4, s.y - 4);
    }

    void OnPaint(wxPaintEvent&)
    {
        wxPaintDC dc(this);
        for (int i = 0; i < 3; i++)
        {
            const wxRect r = Box(i);
            wxRendererNative::Get().DrawPushButton(this, dc, r);
            dc.DrawLabel(Labels[i], r, wxALIGN_CENTER);
        }
    }

    void OnUp(wxMouseEvent& e)
    {
        for (int i = 0; i < 3; i++)
            if (Box(i).Contains(e.GetPosition())) Log("painted " + Labels[i]);
    }
};

// A window whose accessible object reports three pressable children without windows of their own.
class VirtualButtonsAccessible : public wxWindowAccessible
{
public:
    using wxWindowAccessible::wxWindowAccessible;

    wxAccStatus GetName(int childId, wxString* name) override
    {
        *name = childId == wxACC_SELF ? wxString("Virtual buttons") : wxString::Format("Virtual %d", childId);
        return wxACC_OK;
    }
    wxAccStatus GetRole(int childId, wxAccRole* role) override
    {
        *role = childId == wxACC_SELF ? wxROLE_SYSTEM_GROUPING : wxROLE_SYSTEM_PUSHBUTTON;
        return wxACC_OK;
    }
    wxAccStatus GetChildCount(int* count) override { *count = 3; return wxACC_OK; }
    wxAccStatus GetChild(int childId, wxAccessible** child) override
    {
        if (childId < 0 || childId > 3) return wxACC_FAIL;
        *child = childId == wxACC_SELF ? this : nullptr;
        return wxACC_OK;
    }
    wxAccStatus GetLocation(wxRect& rect, int childId) override
    {
        const wxRect all = GetWindow()->GetScreenRect();
        if (childId == wxACC_SELF) rect = all;
        else rect = wxRect(all.x + (childId - 1) * (all.width / 3), all.y, all.width / 3, all.height);
        return wxACC_OK;
    }
    wxAccStatus HitTest(const wxPoint& pt, int* childId, wxAccessible** childObject) override
    {
        for (int n = 1; n <= 3; n++)
        {
            wxRect r;
            GetLocation(r, n);
            if (r.Contains(pt))
            {
                *childId = n;
                *childObject = nullptr;
                return wxACC_OK;
            }
        }
        *childId = wxACC_SELF;
        *childObject = this;
        return wxACC_OK;
    }
    wxAccStatus GetState(int childId, long* state) override
    {
        if (childId == wxACC_SELF) return wxWindowAccessible::GetState(childId, state);
        *state = wxACC_STATE_SYSTEM_FOCUSABLE;
        return wxACC_OK;
    }
    wxAccStatus GetDefaultAction(int childId, wxString* action) override
    {
        *action = childId == wxACC_SELF ? wxString() : wxString("Press");
        return wxACC_OK;
    }
    wxAccStatus DoDefaultAction(int childId) override
    {
        if (childId == wxACC_SELF) return wxACC_NOT_SUPPORTED;
        Log(wxString::Format("virtual %d", childId));
        return wxACC_OK;
    }
    wxAccStatus GetValue(int childId, wxString* v) override
    {
        if (childId == wxACC_SELF) return wxACC_NOT_IMPLEMENTED;
        v->clear();
        return wxACC_OK;
    }
    wxAccStatus GetDescription(int, wxString* d) override { d->clear(); return wxACC_OK; }
    wxAccStatus GetHelpText(int, wxString* h) override { h->clear(); return wxACC_OK; }
    wxAccStatus GetKeyboardShortcut(int, wxString* k) override { k->clear(); return wxACC_OK; }
};

class VirtualButtons : public wxWindow
{
public:
    VirtualButtons(wxWindow* parent, int id) : wxWindow(parent, id, wxDefaultPosition, wxDefaultSize, wxBORDER_SIMPLE)
    {
        SetAccessible(new VirtualButtonsAccessible(this));
        Bind(wxEVT_PAINT, [this](wxPaintEvent&)
        {
            wxPaintDC dc(this);
            const wxSize s = GetClientSize();
            for (int i = 0; i < 3; i++)
                dc.DrawLabel(wxString::Format("Virtual %d", i + 1), wxRect(i * s.x / 3, 0, s.x / 3, s.y), wxALIGN_CENTER);
        });
    }
};

// The grid's Action column: a painted "Run" button.
class RunButtonRenderer : public wxGridCellStringRenderer
{
public:
    void Draw(wxGrid& grid, wxGridCellAttr& attr, wxDC& dc, const wxRect& rect, int row, int col, bool isSelected) override
    {
        wxGridCellRenderer::Draw(grid, attr, dc, rect, row, col, isSelected);
        wxRect r = rect;
        r.Deflate(2);
        wxRendererNative::Get().DrawPushButton(&grid, dc, r);
        dc.DrawLabel("Run", r, wxALIGN_CENTER);
    }
    wxGridCellRenderer* Clone() const override { return new RunButtonRenderer; }
};

// The virtual list: 100,000 rows made on demand.
class VirtualRows : public wxDataViewVirtualListModel
{
public:
    VirtualRows() : wxDataViewVirtualListModel(100000) {}

    unsigned int GetColumnCount() const override { return 2; }
    wxString GetColumnType(unsigned int) const override { return "string"; }
    void GetValueByRow(wxVariant& v, unsigned int row, unsigned int col) const override
    {
        if (col == 0) v = "Row " + Digits(static_cast<int>(row) + 1, 6);
        else v = wxString::Format("%u", (row * 7) % 1000);
    }
    bool SetValueByRow(const wxVariant&, unsigned int, unsigned int) override { return false; }
};

wxBitmap Swatch(int size, const wxColour& c, bool round)
{
    wxBitmap bmp(size, size, 32);
    bmp.UseAlpha();
    {
        wxMemoryDC dc(bmp);
        dc.SetBackground(*wxWHITE_BRUSH);
        dc.Clear();
        dc.SetBrush(wxBrush(c));
        dc.SetPen(*wxTRANSPARENT_PEN);
        if (round) dc.DrawEllipse(1, 1, size - 2, size - 2);
        else dc.DrawRectangle(2, 2, size - 4, size - 4);
    }
    return bmp;
}

// ---------------------------------------------------------------------------- the window

class ControlsFrame : public wxFrame
{
public:
    ControlsFrame()
        : wxFrame(nullptr, wxID_ANY, wxString::Format("UIA Fixture: controls (%s)", FrameworkKey()), wxPoint(40, 40))
    {
        BuildMenu();
        BuildStatusBar();
        auto* root = new wxPanel(this);
        auto* sizer = new wxBoxSizer(wxVERTICAL);
        sizer->Add(BuildTools(root), 0, wxEXPAND);
        auto* tabs = NewNotebook(root, Id::kinds, 0);
        tabs->AddPage(TextPage(tabs), "Text");
        tabs->AddPage(ChoicesPage(tabs), "Choices");
        tabs->AddPage(DatesPage(tabs), "Dates");
        tabs->AddPage(ListsPage(tabs), "Lists");
        tabs->AddPage(GridPage(tabs), "Grid");
        tabs->AddPage(PropertiesPage(tabs), "Properties");
        tabs->AddPage(ScrollPage(tabs), "Scrolling");
        tabs->AddPage(OddPage(tabs), "Odd");
        tabs->AddPage(WindowsPage(tabs), "Windows");
        tabs->Bind(wxEVT_NOTEBOOK_PAGE_CHANGED, [tabs](wxBookCtrlEvent& e)
        {
            if (e.GetEventObject() == tabs && e.GetSelection() >= 0) Changed("kinds", tabs->GetPageText(e.GetSelection()));
            e.Skip();
        });
        sizer->Add(tabs, 1, wxEXPAND);
        root->SetSizer(sizer);
        Bind(wxEVT_MENU, &ControlsFrame::OnCommand, this);
        SetClientSize(1100, 760);
    }

private:
    wxStatusBar* m_status = nullptr;
    wxGauge* m_statusGauge = nullptr;
    wxAuiToolBar* m_tools = nullptr;

    void Status(const wxString& text)
    {
        m_status->SetStatusText(text, 0);
        Changed("statusText", text);
    }

    // ------------------------------------------------------------------ bars

    void BuildMenu()
    {
        auto* file = new wxMenu;
        file->Append(Id::menuNew, "&New");
        file->Append(Id::menuOpen, "&Open project...");
        auto* recent = new wxMenu;
        recent->Append(Id::recentA, "project-a.cfg");
        recent->Append(Id::recentB, "project-b.cfg");
        file->Append(Id::menuRecent, "&Recent", recent);
        file->AppendSeparator();
        file->Append(Id::menuExit, "E&xit");
        auto* view = new wxMenu;
        view->AppendCheckItem(Id::menuGrid, "Show &grid");
        auto* zoom = new wxMenu;
        zoom->Append(Id::zoom50, "50 %");
        zoom->Append(Id::zoom100, "100 %");
        zoom->Append(Id::zoom200, "200 %");
        view->Append(Id::menuZoom, "&Zoom", zoom);
        auto* bar = new wxMenuBar;
        bar->Append(file, "&File");
        bar->Append(view, "&View");
        SetMenuBar(bar);
    }

    void BuildStatusBar()
    {
        m_status = new wxStatusBar(this, Id::statusBar);
        const int widths[] = {-1, 140};
        m_status->SetFieldsCount(2, widths);
        SetStatusBar(m_status);
        SetStatusBarPane(-1); // no menu help texts over the status text
        m_status->SetStatusText("Ready", 0);
        m_statusGauge = new wxGauge(m_status, Id::statusProgress, 100);
        m_statusGauge->SetValue(40);
        m_status->Bind(wxEVT_SIZE, [this](wxSizeEvent& e)
        {
            wxRect r;
            if (m_status->GetFieldRect(1, r)) m_statusGauge->SetSize(r.Deflate(2));
            e.Skip();
        });
    }

    wxAuiToolBar* BuildTools(wxWindow* parent)
    {
        m_tools = new wxAuiToolBar(parent, Id::mainTools, wxDefaultPosition, wxDefaultSize,
                                   wxAUI_TB_DEFAULT_STYLE | wxAUI_TB_TEXT | wxAUI_TB_HORZ_LAYOUT);
        m_tools->AddTool(Id::toolRefresh, "Refresh", wxBitmapBundle(), "Refresh");
        m_tools->AddTool(Id::toolPin, "Pin", wxBitmapBundle(), "Pin", wxITEM_CHECK);
        m_tools->AddSeparator();
        m_tools->AddTool(Id::toolExport, "Export", wxBitmapBundle(), "Export");
        m_tools->SetToolDropDown(Id::toolExport, true);
        m_tools->AddTool(Id::toolRecord, "Record", wxBitmapBundle(), "Record");
        m_tools->SetToolDropDown(Id::toolRecord, true);
        m_tools->AddSeparator();
        const wxString palettes[] = {"Iron", "Rainbow", "Gray"};
        auto* palette = Named(new wxChoice(m_tools, Id::toolPalette, wxDefaultPosition, wxSize(100, -1), 3, palettes), "Palette");
        palette->SetSelection(0);
        palette->Bind(wxEVT_CHOICE, [palette](wxCommandEvent&) { Changed("toolPalette", palette->GetStringSelection()); });
        m_tools->AddControl(palette);
        auto* search = Named(new wxTextCtrl(m_tools, Id::toolSearch, "", wxDefaultPosition, wxSize(120, -1)), "Search");
        search->Bind(wxEVT_TEXT, [search](wxCommandEvent&) { Changed("toolSearch", search->GetValue()); });
        m_tools->AddControl(search);
        m_tools->Realize();
        // The drop-downs: Export opens its menu from anywhere on it, Record only from its arrow
        // (its button part is a tool command).
        m_tools->Bind(wxEVT_AUITOOLBAR_TOOL_DROPDOWN, [this](wxAuiToolBarEvent& e)
        {
            wxMenu menu;
            if (e.GetId() == Id::toolExport)
            {
                menu.Append(Id::exportCsv, "CSV");
                menu.Append(Id::exportTiff, "TIFF");
            }
            else if (e.GetId() == Id::toolRecord && e.IsDropDownClicked())
            {
                menu.Append(Id::record10, "Record 10 s");
                menu.Append(Id::record60, "Record 60 s");
            }
            else
            {
                e.Skip();
                return;
            }
            m_tools->PopupMenu(&menu, e.GetItemRect().GetBottomLeft());
        });
        return m_tools;
    }

    void OnCommand(wxCommandEvent& e)
    {
        static const std::map<int, wxString> logged = {
            {Id::menuNew, "menuNew"}, {Id::menuOpen, "menuOpen"}, {Id::recentA, "recentA"}, {Id::recentB, "recentB"},
            {Id::menuExit, "menuExit"}, {Id::exportCsv, "exportCsv"}, {Id::exportTiff, "exportTiff"},
            {Id::record10, "record10"}, {Id::record60, "record60"}, {Id::contextCopy, "contextCopy"}, {Id::contextReset, "contextReset"},
        };
        const int id = e.GetId();
        if (auto it = logged.find(id); it != logged.end()) Log("menu " + it->second);
        switch (id)
        {
            case Id::menuNew: Status("New project"); break;
            case Id::menuOpen: OpenProjectDialog(); break;
            case Id::menuGrid: Changed("menuGrid", Bool(e.IsChecked())); break;
            case Id::zoom50: Changed("zoom", "50 %"); break;
            case Id::zoom100: Changed("zoom", "100 %"); break;
            case Id::zoom200: Changed("zoom", "200 %"); break;
            case Id::toolRefresh: Status("Refreshed"); break;
            case Id::toolPin: Changed("toolPin", Bool(m_tools->GetToolToggled(Id::toolPin))); break;
            case Id::toolRecord: Log("tool record"); break;
            default:
                if (logged.find(id) == logged.end()) e.Skip();
                break;
        }
    }

    void OpenProjectDialog()
    {
        FxDialog d(this, "Open project", wxSize(320, 120));
        auto* box = Named(new wxTextCtrl(&d, Id::projectName, "default.cfg", wxPoint(12, 12), wxSize(290, -1)), "Project name");
        auto* ok = new wxButton(&d, Id::projectOk, "OK", wxPoint(130, 70), wxSize(80, -1));
        auto* cancel = new wxButton(&d, Id::projectCancel, "Cancel", wxPoint(220, 70), wxSize(80, -1));
        ok->SetDefault();
        d.SetAffirmativeId(Id::projectOk);
        d.SetEscapeId(Id::projectCancel);
        ok->Bind(wxEVT_BUTTON, [&d](wxCommandEvent&) { d.EndModal(wxID_OK); });
        cancel->Bind(wxEVT_BUTTON, [&d](wxCommandEvent&) { d.EndModal(wxID_CANCEL); });
        d.CenterOnParent();
        const int r = d.ShowModal();
        Changed("openProject", r == wxID_OK ? box->GetValue() : wxString("canceled"));
    }

    // ------------------------------------------------------------------ pages

    static wxWindow* TextPage(wxNotebook* nb)
    {
        Rows rows{NewPage(nb, Id::textPage, "Text")};
        auto* single = rows.Row("Single line", [](wxWindow* p) { return new wxTextCtrl(p, Id::singleLine, "Model A"); });
        single->Bind(wxEVT_TEXT, [single](wxCommandEvent&) { Changed("singleLine", single->GetValue()); });
        auto* multi = rows.Row("Multi line", [](wxWindow* p)
        {
            return new wxTextCtrl(p, Id::multiLine, "line 1\nline 2\nline 3", wxDefaultPosition, wxDefaultSize, wxTE_MULTILINE);
        }, 260, 60);
        multi->Bind(wxEVT_TEXT, [multi](wxCommandEvent&)
        {
            wxString v = multi->GetValue();
            v.Replace("\r\n", "|");
            v.Replace("\n", "|");
            Changed("multiLine", v);
        });
        auto* masked = rows.Row("Masked date", [](wxWindow* p) { return new MaskedDate(p, Id::maskedDate, "15.06.2026"); }, 120);
        masked->Bind(wxEVT_TEXT, [masked](wxCommandEvent&) { Changed("maskedDate", masked->GetValue()); });
        auto* rich = rows.Row("Rich text", [](wxWindow* p)
        {
            auto* r = new wxRichTextCtrl(p, Id::richText, "", wxDefaultPosition, wxDefaultSize, wxRE_MULTILINE | wxBORDER_THEME);
            r->SetValue("Plain and bold text.");
            wxTextAttr bold;
            bold.SetFontWeight(wxFONTWEIGHT_BOLD);
            r->SetStyle(10, 14, bold);
            return r;
        }, 260, 60);
        rich->Bind(wxEVT_TEXT, [rich](wxCommandEvent&) { Changed("richText", rich->GetValue()); });
        auto* password = rows.Row("Password", [](wxWindow* p)
        {
            return new wxTextCtrl(p, Id::password, "secret", wxDefaultPosition, wxDefaultSize, wxTE_PASSWORD);
        }, 160);
        password->Bind(wxEVT_TEXT, [password](wxCommandEvent&)
        {
            Changed("password", wxString::Format("length %zu", password->GetValue().length()));
        });
        rows.Row("Read only", [](wxWindow* p)
        {
            return new wxTextCtrl(p, Id::readOnly, "fixed value", wxDefaultPosition, wxDefaultSize, wxTE_READONLY);
        }, 160);
        // The link has no accessible name of its own: through wxAccessible the native link
        // (SysLink) would lose its Hyperlink child, so UIA names the control by its text.
        auto* link = rows.Row("Link", [](wxWindow* p)
        {
            return new wxHyperlinkCtrl(p, Id::manualLink, "Open the manual", "https://example.invalid/manual");
        }, 160, 0, false);
        link->Bind(wxEVT_HYPERLINK, [](wxHyperlinkEvent&) { Log("link manual"); });
        // No accessible name: UIA has to take it from the label before it.
        auto* serial = rows.Row("&Serial number:", [](wxWindow* p) { return new wxTextCtrl(p, Id::serialNumber, ""); }, 160, 0, false);
        serial->Bind(wxEVT_TEXT, [serial](wxCommandEvent&) { Changed("serialNumber", serial->GetValue()); });
        rows.Finish();
        return rows.page;
    }

    static wxWindow* ChoicesPage(wxNotebook* nb)
    {
        Rows rows{NewPage(nb, Id::choicesPage, "Choices")};
        auto* three = rows.Row("Three-state", [](wxWindow* p)
        {
            return new wxCheckBox(p, Id::threeState, "Use reference", wxDefaultPosition, wxDefaultSize,
                                  wxCHK_3STATE | wxCHK_ALLOW_3RD_STATE_FOR_USER);
        });
        three->Bind(wxEVT_CHECKBOX, [three](wxCommandEvent&)
        {
            const auto s = three->Get3StateValue();
            Changed("threeState", s == wxCHK_CHECKED ? "Checked" : s == wxCHK_UNCHECKED ? "Unchecked" : "Indeterminate");
        });
        // The group's own text is its name.
        auto* unit = rows.Row("Unit", [](wxWindow* p) { return new wxStaticBox(p, Id::unitGroup, "Unit"); }, 300, 52, false);
        const std::pair<int, const char*> units[] = {{Id::unitCelsius, "Celsius"}, {Id::unitFahrenheit, "Fahrenheit"}, {Id::unitKelvin, "Kelvin"}};
        int x = 10;
        for (const auto& [id, text] : units)
        {
            auto* rb = new wxRadioButton(unit, id, text, wxPoint(x, 20), wxSize(90, -1), id == Id::unitCelsius ? wxRB_GROUP : 0);
            if (id == Id::unitCelsius) rb->SetValue(true);
            const wxString name = text;
            rb->Bind(wxEVT_RADIOBUTTON, [rb, name](wxCommandEvent&) { if (rb->GetValue()) Changed("unit", name); });
            x += 95;
        }
        auto* editable = rows.Row("Editable combo", [](wxWindow* p)
        {
            const wxString items[] = {"Model A", "Model B", "Model C"};
            return new wxComboBox(p, Id::editableCombo, "Model A", wxDefaultPosition, wxDefaultSize, 3, items, wxCB_DROPDOWN);
        }, 200);
        editable->Bind(wxEVT_TEXT, [editable](wxCommandEvent&) { Changed("editableCombo", editable->GetValue()); });
        auto* list = rows.Row("List combo", [](wxWindow* p)
        {
            const wxString items[] = {"Low", "Medium", "High"};
            auto* c = new wxChoice(p, Id::listCombo, wxDefaultPosition, wxDefaultSize, 3, items);
            c->SetSelection(1);
            return c;
        }, 200);
        list->Bind(wxEVT_CHOICE, [list](wxCommandEvent&) { Changed("listCombo", list->GetStringSelection()); });
        auto* simple = rows.Row("Simple combo", [](wxWindow* p)
        {
            const wxString items[] = {"Alpha", "Beta", "Gamma"};
            return new wxComboBox(p, Id::simpleCombo, "", wxDefaultPosition, wxDefaultSize, 3, items, wxCB_SIMPLE);
        }, 200, 80);
        simple->Bind(wxEVT_COMBOBOX, [simple](wxCommandEvent&) { Changed("simpleCombo", simple->GetStringSelection()); });
        auto* multi = rows.Row("Multi-select list", [](wxWindow* p)
        {
            wxArrayString items;
            for (int i = 1; i <= 8; i++) items.Add(wxString::Format("Channel %d", i));
            return new wxListBox(p, Id::multiList, wxDefaultPosition, wxDefaultSize, items, wxLB_EXTENDED);
        }, 200, 90);
        multi->Bind(wxEVT_LISTBOX, [multi](wxCommandEvent&)
        {
            wxArrayInt sel;
            multi->GetSelections(sel);
            wxArrayString parts;
            for (int i : sel) parts.Add(multi->GetString(i));
            Changed("multiList", Join(parts));
        });
        auto* checks = rows.Row("Checked list", [](wxWindow* p)
        {
            wxArrayString items;
            for (int i = 1; i <= 5; i++) items.Add(wxString::Format("Alarm %d", i));
            return new wxCheckListBox(p, Id::checkedList, wxDefaultPosition, wxDefaultSize, items);
        }, 200, 90);
        checks->Bind(wxEVT_CHECKLISTBOX, [checks](wxCommandEvent&)
        {
            wxArrayString parts;
            for (unsigned i = 0; i < checks->GetCount(); i++)
                if (checks->IsChecked(i)) parts.Add(checks->GetString(i));
            Changed("checkedList", Join(parts));
        });
        // wx has no spin box of words: a text box with a spin button beside it.
        auto* domain = rows.Row("Domain up-down", [](wxWindow* p) { return new wxTextCtrl(p, Id::domainUpDown, "Low"); }, 100);
        auto* spin = new wxSpinButton(rows.page, Id::domainUpDownSpin, wxPoint(272, domain->GetPosition().y),
                                      wxSize(18, domain->GetSize().y), wxSP_VERTICAL);
        spin->SetRange(-1000, 1000);
        spin->SetValue(0);
        auto words = std::make_shared<std::vector<wxString>>(std::vector<wxString>{"High", "Medium", "Low"});
        auto step = [domain, spin, words](int delta)
        {
            auto it = std::find(words->begin(), words->end(), domain->GetValue());
            int i = it == words->end() ? 2 : static_cast<int>(it - words->begin());
            i = std::clamp(i + delta, 0, 2);
            domain->SetValue((*words)[i]);
            spin->SetValue(0);
        };
        spin->Bind(wxEVT_SPIN_UP, [step](wxSpinEvent&) { step(-1); });
        spin->Bind(wxEVT_SPIN_DOWN, [step](wxSpinEvent&) { step(1); });
        auto last = std::make_shared<wxString>("Low");
        domain->Bind(wxEVT_TEXT, [domain, words, last](wxCommandEvent&)
        {
            const wxString v = domain->GetValue();
            if (v != *last && std::find(words->begin(), words->end(), v) != words->end())
            {
                *last = v;
                Changed("domainUpDown", v);
            }
        });
        auto* dec = rows.Row("Decimal up-down", [](wxWindow* p)
        {
            auto* d = new wxSpinCtrlDouble(p, Id::decimalUpDown, "", wxDefaultPosition, wxDefaultSize, wxSP_ARROW_KEYS, 0, 1000, 12.5, 1);
            d->SetDigits(2);
            return d;
        }, 120);
        dec->Bind(wxEVT_SPINCTRLDOUBLE, [dec](wxSpinDoubleEvent&) { Changed("decimalUpDown", Inv(dec->GetValue())); });
        auto* track = rows.Row("Track bar", [](wxWindow* p)
        {
            auto* s = new wxSlider(p, Id::trackBar, 30, 0, 100, wxDefaultPosition, wxDefaultSize, wxSL_HORIZONTAL | wxSL_AUTOTICKS);
            s->SetTickFreq(10);
            return s;
        }, 260, 45);
        track->Bind(wxEVT_SLIDER, [track](wxCommandEvent&) { Changed("trackBar", wxString::Format("%d", track->GetValue())); });
        rows.Row("Progress", [](wxWindow* p)
        {
            auto* g = new wxGauge(p, Id::progressBar, 100);
            g->SetValue(65);
            return g;
        }, 260);
        // What the app reads when it looks.
        auto* log = rows.Row("Check", [](wxWindow* p) { return new wxButton(p, Id::logValues, "Log values"); }, 120, 0, false);
        log->Bind(wxEVT_BUTTON, [dec, domain](wxCommandEvent&)
        {
            Log("values decimalUpDown=" + Inv(dec->GetValue()) + " domainUpDown=" + domain->GetValue());
        });
        rows.Finish();
        return rows.page;
    }

    static wxWindow* DatesPage(wxNotebook* nb)
    {
        Rows rows{NewPage(nb, Id::datesPage, "Dates")};
        auto picker = [&rows](const wxString& label, int id, const wxString& logId, long style, const wchar_t* format, long extra, int width)
        {
            auto* p = rows.Row(label, [&](wxWindow* page)
            {
                auto* d = new DateTimePicker(page, id, wxDefaultPosition, wxDefaultSize, style, format, extra);
                d->SetSystemTime(&Start);
                return d;
            }, width);
            p->onChange = [p, logId] { Changed(logId, p->LogValue()); };
            return p;
        };
        picker("Short date", Id::shortDate, "shortDate", wxDP_DROPDOWN | wxDP_SHOWCENTURY, nullptr, 0, 160);
        picker("Long date", Id::longDate, "longDate", wxDP_DROPDOWN, nullptr, DTS_LONGDATEFORMAT, 260);
        auto* time = rows.Row("Time only", [](wxWindow* page)
        {
            auto* t = new TimePicker(page, Id::timeOnly, wxDefaultPosition, wxDefaultSize, wxTP_DEFAULT, nullptr);
            t->SetSystemTime(&Start);
            return t;
        }, 120);
        time->onChange = [time] { Changed("timeOnly", time->LogValue()); };
        picker("Custom", Id::customDate, "customDate", wxDP_DROPDOWN, L"dd.MM.yyyy HH:mm", 0, 160);
        auto* optional = picker("Optional date", Id::optionalDate, "optionalDate", wxDP_DROPDOWN | wxDP_SHOWCENTURY | wxDP_ALLOWNONE, nullptr, 0, 160);
        optional->SetSystemTime(nullptr);
        auto* calendar = rows.Row("Calendar", [](wxWindow* page)
        {
            return new wxCalendarCtrl(page, Id::calendar, wxDateTime(15, wxDateTime::Jun, 2026, 8, 30));
        }, 260);
        calendar->SetSize(calendar->GetBestSize());
        calendar->Bind(wxEVT_CALENDAR_SEL_CHANGED, [calendar](wxCalendarEvent&) { Changed("calendar", LogDate(calendar->GetDate())); });
        rows.top += 160;
        rows.Finish();
        return rows.page;
    }

    static wxWindow* ListsPage(wxNotebook* nb)
    {
        auto* page = NewPage(nb, Id::listsPage, "Lists");

        // Details list (generic wxDataViewListCtrl): a check box column, Serial, Model, Status.
        // wx's generic list has no groups (a tree model would make it an outline instead).
        auto* details = new wxDataViewListCtrl(page, Id::detailsView, wxPoint(12, 12), wxSize(520, 260), wxDV_SINGLE | wxDV_ROW_LINES);
        details->SetName("Cameras");
        details->AppendToggleColumn("", wxDATAVIEW_CELL_ACTIVATABLE, 30);
        details->AppendTextColumn("Serial", wxDATAVIEW_CELL_INERT, 120);
        details->AppendTextColumn("Model", wxDATAVIEW_CELL_INERT, 120);
        details->AppendTextColumn("Status", wxDATAVIEW_CELL_INERT, 120);
        for (int i = 1; i <= 200; i++)
        {
            wxVector<wxVariant> row;
            row.push_back(false);
            row.push_back("Camera " + Digits(i, 3));
            row.push_back(i % 3 == 0 ? "Model B" : "Model A");
            row.push_back(i % 2 == 0 ? "connected" : "offline");
            details->AppendItem(row);
        }
        details->Bind(wxEVT_DATAVIEW_SELECTION_CHANGED, [details](wxDataViewEvent&)
        {
            const int row = details->GetSelectedRow();
            if (row != wxNOT_FOUND) Changed("detailsView", details->GetTextValue(row, 1));
        });
        details->Bind(wxEVT_DATAVIEW_ITEM_VALUE_CHANGED, [details](wxDataViewEvent& e)
        {
            const int row = details->ItemToRow(e.GetItem());
            if (row != wxNOT_FOUND && e.GetColumn() == 0)
                Changed("detailsView.checked", details->GetTextValue(row, 1) + "=" + Bool(details->GetToggleValue(row, 0)));
        });

        // Icon view: the native list view (wx has no generic icon view).
        auto* icons = Named(new wxListCtrl(page, Id::iconView, wxPoint(545, 12), wxSize(520, 260), wxLC_ICON | wxLC_SINGLE_SEL), "Icons");
        auto* images = new wxImageList(32, 32);
        images->Add(Swatch(32, wxColour(70, 130, 180), false));
        icons->AssignImageList(images, wxIMAGE_LIST_NORMAL);
        for (int i = 1; i <= 30; i++) icons->InsertItem(i - 1, "Icon " + TwoDigits(i), 0);
        icons->Bind(wxEVT_LIST_ITEM_SELECTED, [icons](wxListEvent& e) { Changed("iconView", icons->GetItemText(e.GetIndex())); });

        // Virtual list (generic wxDataViewCtrl over a virtual model): 100,000 rows made on demand.
        auto* virt = new wxDataViewCtrl(page, Id::virtualView, wxPoint(12, 285), wxSize(520, 300), wxDV_SINGLE);
        virt->SetName("Virtual rows");
        wxObjectDataPtr<VirtualRows> model(new VirtualRows);
        virt->AssociateModel(model.get());
        virt->AppendTextColumn("Row", 0, wxDATAVIEW_CELL_INERT, 160);
        virt->AppendTextColumn("Value", 1, wxDATAVIEW_CELL_INERT, 120);
        virt->Bind(wxEVT_DATAVIEW_SELECTION_CHANGED, [virt, m = model.get()](wxDataViewEvent&)
        {
            const wxDataViewItem item = virt->GetSelection();
            if (item.IsOk()) Changed("virtualView", "Row " + Digits(static_cast<int>(m->GetRow(item)) + 1, 6));
        });

        // Tree with check boxes (generic wxTreeListCtrl, a wxDataViewCtrl inside).
        auto* tree = new wxTreeListCtrl(page, Id::checkTree, wxPoint(545, 285), wxSize(520, 300), wxTL_CHECKBOX | wxTL_SINGLE | wxTL_NO_HEADER);
        tree->SetLabel("Channels");
        tree->GetDataView()->SetName("Channels");
        tree->AppendColumn("Channel", 400);
        const wxTreeListItem root = tree->GetRootItem();
        const wxTreeListItem sensors = tree->AppendItem(root, "Sensors");
        tree->AppendItem(sensors, "Sensor A");
        tree->AppendItem(sensors, "Sensor B");
        const wxTreeListItem lazy = tree->AppendItem(root, "Lazy group");
        tree->AppendItem(lazy, "(loading)");
        wxTreeListItem chain = tree->AppendItem(root, "Level 1");
        for (int d = 2; d <= 5; d++) chain = tree->AppendItem(chain, wxString::Format("Level %d", d));
        tree->Bind(wxEVT_TREELIST_ITEM_EXPANDING, [tree, lazy](wxTreeListEvent& e)
        {
            const wxTreeListItem child = tree->GetFirstChild(e.GetItem());
            if (e.GetItem() == lazy && child.IsOk() && tree->GetItemText(child) == "(loading)" && !tree->GetNextSibling(child).IsOk())
            {
                tree->DeleteItem(child);
                for (int i = 1; i <= 3; i++) tree->AppendItem(lazy, wxString::Format("Lazy item %d", i));
                Log("tree loaded lazy");
            }
        });
        tree->Bind(wxEVT_TREELIST_SELECTION_CHANGED, [tree](wxTreeListEvent&)
        {
            wxTreeListItem item = tree->GetSelection();
            if (!item.IsOk()) return;
            wxString path;
            for (; item.IsOk() && item != tree->GetRootItem(); item = tree->GetItemParent(item))
                path = path.empty() ? tree->GetItemText(item) : tree->GetItemText(item) + "\\" + path;
            Changed("checkTree", path);
        });
        tree->Bind(wxEVT_TREELIST_ITEM_CHECKED, [tree](wxTreeListEvent& e)
        {
            Changed("checkTree.checked", tree->GetItemText(e.GetItem()) + "=" + Bool(tree->GetCheckedState(e.GetItem()) == wxCHK_CHECKED));
        });
        page->SetVirtualSize(1080, 600);
        return page;
    }

    static wxWindow* GridPage(wxNotebook* nb)
    {
        auto* page = new wxPanel(nb, Id::gridPage);
        page->SetLabel("Grid");
        auto* grid = new wxGrid(page, Id::grid);
        grid->SetName("Items");
        grid->CreateGrid(500, 5);
        grid->SetRowLabelSize(40);
        const wxString cols[] = {"Name", "Enabled", "Mode", "Value", "Action"};
        for (int c = 0; c < 5; c++) grid->SetColLabelValue(c, cols[c]);
        grid->SetColFormatBool(1);
        auto* mode = new wxGridCellAttr;
        const wxString modes[] = {"Auto", "Manual", "Off"};
        mode->SetEditor(new wxGridCellChoiceEditor(3, modes));
        grid->SetColAttr(2, mode);
        auto* action = new wxGridCellAttr;
        action->SetRenderer(new RunButtonRenderer);
        action->SetReadOnly();
        grid->SetColAttr(4, action);
        auto fill = [grid](const std::vector<int>& order)
        {
            for (size_t r = 0; r < order.size(); r++)
            {
                const int i = order[r];
                grid->SetCellValue(static_cast<int>(r), 0, "Item " + Digits(i, 3));
                grid->SetCellValue(static_cast<int>(r), 1, i % 2 == 0 ? "1" : "");
                grid->SetCellValue(static_cast<int>(r), 2, "Auto");
                grid->SetCellValue(static_cast<int>(r), 3, wxString::Format("%d", i * 10));
                grid->SetCellValue(static_cast<int>(r), 4, "Run");
            }
        };
        std::vector<int> order(500);
        for (int i = 0; i < 500; i++) order[i] = i + 1;
        fill(order);
        grid->Bind(wxEVT_GRID_CELL_CHANGED, [grid](wxGridEvent& e)
        {
            const int r = e.GetRow(), c = e.GetCol();
            const wxString v = c == 1 ? Bool(grid->GetCellValue(r, c) == "1") : grid->GetCellValue(r, c);
            Changed("grid[" + grid->GetCellValue(r, 0) + "," + grid->GetColLabelValue(c) + "]", v);
        });
        grid->Bind(wxEVT_GRID_CELL_LEFT_CLICK, [grid](wxGridEvent& e)
        {
            if (e.GetCol() == 4) Log("grid run " + grid->GetCellValue(e.GetRow(), 0));
            e.Skip();
        });
        // Sorting by a column header: the rows' cells are sorted as text (Value as a number).
        grid->Bind(wxEVT_GRID_COL_SORT, [grid](wxGridEvent& e)
        {
            const int col = e.GetCol();
            if (col < 0 || col == 4) return;
            const bool ascending = !(grid->IsSortingBy(col) && grid->IsSortOrderAscending());
            std::vector<std::vector<wxString>> rows(grid->GetNumberRows(), std::vector<wxString>(5));
            for (int r = 0; r < grid->GetNumberRows(); r++)
                for (int c = 0; c < 5; c++) rows[r][c] = grid->GetCellValue(r, c);
            std::stable_sort(rows.begin(), rows.end(), [col, ascending](const auto& a, const auto& b)
            {
                bool less;
                if (col == 3)
                {
                    long x = 0, y = 0;
                    a[col].ToLong(&x);
                    b[col].ToLong(&y);
                    less = ascending ? x < y : y < x;
                }
                else less = ascending ? a[col] < b[col] : b[col] < a[col];
                return less;
            });
            for (int r = 0; r < grid->GetNumberRows(); r++)
                for (int c = 0; c < 5; c++) grid->SetCellValue(r, c, rows[r][c]);
            grid->SetSortingColumn(col, ascending);
            Changed("grid.sort", grid->GetColLabelValue(col) + (ascending ? " Ascending" : " Descending"));
        });
        auto* sizer = new wxBoxSizer(wxVERTICAL);
        sizer->Add(grid, 1, wxEXPAND);
        page->SetSizer(sizer);
        return page;
    }

    static wxWindow* PropertiesPage(wxNotebook* nb)
    {
        auto* page = new wxPanel(nb, Id::propertiesPage);
        page->SetLabel("Properties");
        auto* pg = new wxPropertyGrid(page, Id::properties, wxDefaultPosition, wxDefaultSize, wxPG_DEFAULT_STYLE | wxPG_SPLITTER_AUTO_CENTER);
        pg->SetLabel("Properties");
        pg->Append(new wxPropertyCategory("Camera"));
        pg->Append(new wxStringProperty("Name", "Name", "Model A"));
        pg->Append(new wxFloatProperty("Emissivity", "Emissivity", 0.95));
        pg->Append(new wxBoolProperty("Enabled", "Enabled", true));
        wxPGChoices modes;
        modes.Add("Auto");
        modes.Add("Manual");
        modes.Add("Off");
        pg->Append(new wxEnumProperty("Mode", "Mode", modes, 0));
        pg->Append(new wxPropertyCategory("Look"));
        pg->Append(new wxColourProperty("Color", "Color", *wxRED));
        auto* started = new wxDateProperty("Started", "Started", wxDateTime(15, wxDateTime::Jun, 2026, 8, 30));
        started->SetDateValue(wxDateTime(15, wxDateTime::Jun, 2026, 8, 30));
        pg->Append(started);
        pg->Bind(wxEVT_PG_CHANGED, [](wxPropertyGridEvent& e)
        {
            wxPGProperty* p = e.GetProperty();
            const wxString name = p->GetName();
            const wxVariant v = p->GetValue();
            wxString value;
            if (name == "Emissivity") value = Inv(v.GetDouble());
            else if (name == "Enabled") value = Bool(v.GetBool());
            else value = p->GetValueAsString();
            Changed("prop." + name, value);
        });
        auto* sizer = new wxBoxSizer(wxVERTICAL);
        sizer->Add(pg, 1, wxEXPAND);
        page->SetSizer(sizer);
        return page;
    }

    static wxWindow* ScrollPage(wxNotebook* nb)
    {
        auto* page = NewPage(nb, Id::scrollPage, "Scrolling");
        auto* panel = Named(new wxScrolledWindow(page, Id::scrollPanel, wxPoint(12, 12), wxSize(420, 220), wxBORDER_SIMPLE | wxVSCROLL),
                            "Scrolling panel");
        for (int i = 1; i <= 59; i++)
        {
            auto* b = new wxButton(panel, Id::ScrollButton(i), "Button " + TwoDigits(i), wxPoint(8, 8 + (i - 1) * 32), wxSize(160, -1));
            b->Bind(wxEVT_BUTTON, [i](wxCommandEvent&) { Log(wxString::Format("scroll button %d", i)); });
        }
        auto* farButton = new wxButton(panel, Id::farButton, "Far button", wxPoint(8, 8 + 59 * 32), wxSize(160, -1));
        farButton->Bind(wxEVT_BUTTON, [](wxCommandEvent&) { Log("far button"); });
        panel->SetVirtualSize(400, 8 + 60 * 32 + 8);
        panel->SetScrollRate(0, 16);
        page->SetVirtualSize(500, 260);
        return page;
    }

    static wxWindow* OddPage(wxNotebook* nb)
    {
        Rows rows{NewPage(nb, Id::oddPage, "Odd")};
        auto* owner = rows.Row("Owner-drawn list", [](wxWindow* p) { return new OwnerDrawnList(p, Id::ownerDrawnList); }, 160, 70);
        owner->Bind(wxEVT_LISTBOX, [owner](wxCommandEvent&)
        {
            const int sel = owner->GetSelection();
            if (sel >= 0) Changed("ownerDrawnList", OwnerDrawnList::Items[sel]);
        });
        rows.Row("Painted buttons", [](wxWindow* p) { return new PaintedButtons(p, Id::paintedButtons); }, 300, 32);
        // Its own accessible object names it and its three children.
        rows.Row("Virtual buttons", [](wxWindow* p) { return new VirtualButtons(p, Id::virtualButtons); }, 300, 32, false);
        auto* icon = rows.Row("Icon-only button", [](wxWindow* p)
        {
            return new wxBitmapButton(p, Id::iconButton, Swatch(16, wxColour(70, 130, 180), true));
        }, 40, 32, false);
        icon->Bind(wxEVT_BUTTON, [](wxCommandEvent&) { Log("icon button"); });
        auto* left = rows.Row("Duplicate (left)", [](wxWindow* p) { return new wxButton(p, Id::applyLeft, "Apply"); }, 100, 0, false);
        left->Bind(wxEVT_BUTTON, [](wxCommandEvent&) { Log("apply left"); });
        auto* right = rows.Row("Duplicate (right)", [](wxWindow* p) { return new wxButton(p, Id::applyRight, "Apply"); }, 100, 0, false);
        right->Bind(wxEVT_BUTTON, [](wxCommandEvent&) { Log("apply right"); });
        auto* disabled = rows.Row("Disabled", [](wxWindow* p) { return new wxButton(p, Id::disabledButton, "Disabled action"); }, 160, 0, false);
        disabled->Bind(wxEVT_BUTTON, [](wxCommandEvent&) { Log("disabled clicked"); });
        disabled->Disable();
        auto* hidden = rows.Row("Hidden", [](wxWindow* p) { return new wxButton(p, Id::hiddenButton, "Hidden action"); }, 160, 0, false);
        hidden->Hide();
        auto* mnemonic = rows.Row("Mnemonic", [](wxWindow* p) { return new wxButton(p, Id::mnemonicButton, "&Save settings"); }, 160, 0, false);
        mnemonic->Bind(wxEVT_BUTTON, [](wxCommandEvent&) { Log("save settings"); });
        rows.Finish();
        return rows.page;
    }

    wxWindow* WindowsPage(wxNotebook* nb)
    {
        Rows rows{NewPage(nb, Id::windowsPage, "Windows")};
        auto opener = [&rows](const wxString& label, const wxString& text, int id, std::function<void()> open)
        {
            auto* b = rows.Row(label, [&](wxWindow* p) { return new wxButton(p, id, text); }, 200);
            b->Bind(wxEVT_BUTTON, [open](wxCommandEvent&) { open(); });
        };
        opener("Modeless", "Open tool window", Id::openModeless, [this] { OpenModeless(); });
        opener("MDI", "Open documents", Id::openMdi, [this] { OpenMdi(); });
        opener("Message box", "Ask a question", Id::openMessageBox, [this]
        {
            const int r = wxMessageBox("Discard the changes?", "UIA Fixture", wxYES_NO | wxICON_QUESTION, this);
            Changed("messageBox", r == wxYES ? "Yes" : "No");
        });
        opener("Color dialog", "Choose color", Id::openColor, [this]
        {
            wxColourData data;
            data.SetChooseFull(true);
            data.SetColour(*wxRED);
            wxColourDialog d(this, &data);
            if (d.ShowModal() == wxID_OK)
            {
                const wxColour c = d.GetColourData().GetColour();
                Changed("color", wxString::Format("#%02X%02X%02X", c.Red(), c.Green(), c.Blue()));
            }
            else Changed("color", "canceled");
        });
        opener("Font dialog", "Choose font", Id::openFont, [this]
        {
            wxFontData data;
            data.SetInitialFont(wxFont(wxFontInfo(10).FaceName("Segoe UI")));
            wxFontDialog d(this, data);
            if (d.ShowModal() == wxID_OK)
            {
                const wxFont f = d.GetFontData().GetChosenFont();
                Changed("font", f.GetFaceName() + " " + Inv(f.GetFractionalPointSize()));
            }
            else Changed("font", "canceled");
        });
        rows.Label("Context menu");
        auto* target = rows.Place(new wxPanel(rows.page, Id::contextTarget, wxDefaultPosition, wxDefaultSize, wxBORDER_SIMPLE),
                                  200, 60, "Context menu target");
        target->SetBackgroundColour(wxColour(245, 245, 245));
        target->Bind(wxEVT_CONTEXT_MENU, [target](wxContextMenuEvent&)
        {
            wxMenu menu;
            menu.Append(Id::contextCopy, "Copy value");
            menu.Append(Id::contextReset, "Reset");
            target->PopupMenu(&menu);
        });
        rows.Finish();
        return rows.page;
    }

    void OpenModeless()
    {
        auto* w = new wxFrame(this, wxID_ANY, "Tool window", GetPosition() + wxPoint(120, 120), wxDefaultSize,
                              wxDEFAULT_FRAME_STYLE | wxFRAME_FLOAT_ON_PARENT | wxFRAME_NO_TASKBAR);
        auto* panel = new wxPanel(w);
        auto* note = Named(new wxTextCtrl(panel, Id::toolNote, "", wxPoint(12, 12), wxSize(270, -1)), "Note");
        note->Bind(wxEVT_TEXT, [note](wxCommandEvent&) { Changed("toolNote", note->GetValue()); });
        auto* close = new wxButton(panel, Id::toolClose, "Close", wxPoint(200, 70), wxSize(80, -1));
        close->Bind(wxEVT_BUTTON, [w](wxCommandEvent&) { w->Close(); });
        w->Bind(wxEVT_CLOSE_WINDOW, [](wxCloseEvent& e)
        {
            Log("tool window closed");
            e.Skip();
        });
        w->SetClientSize(300, 120);
        ShowFx(w);
        Log("tool window open");
    }

    void OpenMdi()
    {
        auto* host = new wxMDIParentFrame(this, wxID_ANY, "Documents", GetPosition() + wxPoint(80, 80), wxDefaultSize,
                                          wxDEFAULT_FRAME_STYLE | wxFRAME_NO_WINDOW_MENU | wxFRAME_NO_TASKBAR | wxFRAME_FLOAT_ON_PARENT);
        host->SetClientSize(600, 400);
        for (int n = 1; n <= 2; n++)
        {
            auto* child = new wxMDIChildFrame(host, wxID_ANY, wxString::Format("Document %d", n), wxPoint((n - 1) * 30, (n - 1) * 30), wxSize(280, 160));
            auto* box = Named(new wxTextCtrl(child, n == 1 ? Id::documentText1 : Id::documentText2, wxString::Format("Document %d", n),
                                             wxDefaultPosition, wxDefaultSize, wxTE_MULTILINE),
                              "Document text");
            box->Bind(wxEVT_TEXT, [box, n](wxCommandEvent&) { Changed(wxString::Format("document%d", n), box->GetValue()); });
            child->Bind(wxEVT_ACTIVATE, [child](wxActivateEvent& e)
            {
                if (e.GetActive()) Changed("mdiActive", child->GetTitle());
                e.Skip();
            });
            // MDI children start hidden in wx; wxMDIChildFrame::Show also brings the child to the
            // top, which activates the frame, so --no-activate shows them without that.
            ShowFx(child);
        }
        ShowFx(host);
        Log("mdi open");
    }
};
}

wxFrame* CreateControlsFrame() { return new ControlsFrame(); }
