// The "controls" window's pages: one builder per page, each filling a panel the tab control shows.
#pragma once
#include "Ids.h"
#include "Ui.h"

void BuildTextPage(CPanel& page);
void BuildChoicesPage(CPanel& page);
void BuildDatesPage(CPanel& page);
void BuildListsPage(CPanel& page);
void BuildGridPage(CPanel& page);
void BuildPropertiesPage(CPanel& page);
void BuildScrollPage(CPanel& page);
void BuildOddPage(CPanel& page);
void BuildWindowsPage(CPanel& page, CFrameWnd* frame);

/// Lays out labelled rows: a label at the left, the control at x = 170, 8 px between rows.
struct Rows
{
    CPanel& page;
    int top = 12;

    /// Adds the row's label and returns the rectangle for its control (w x h at the current row).
    CRect Next(const CString& label, int w, int h)
    {
        page.Label(label, CRect(12, top + 4, 162, top + 24));
        CRect r(170, top, 170 + w, top + h);
        top += max(h, 24) + 8;
        return r;
    }
};

/// Logs "changed id=value" only when the value differs from the last one logged for the id (Win32
/// sends some notifications twice).
void ChangedOnce(const CString& id, const CString& value);
/// The starting value of an id for ChangedOnce (not logged).
void StartValue(const CString& id, const CString& value);
