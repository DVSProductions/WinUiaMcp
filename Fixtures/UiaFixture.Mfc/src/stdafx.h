#pragma once

#ifndef VC_EXTRALEAN
#define VC_EXTRALEAN
#endif
#define _ATL_CSTRING_EXPLICIT_CONSTRUCTORS
#define _AFX_ALL_WARNINGS
#define _CRT_SECURE_NO_WARNINGS

#include <SDKDDKVer.h>
#include <afxwin.h>
#include <afxext.h>
#include <afxdisp.h>
#include <afxdtctl.h>
#include <afxcmn.h>
#include <afxcontrolbars.h>
#include <afxdialogex.h>
#include <afxdlgs.h>
#include <afxpriv.h>
#include <oleacc.h>
#include <atlbase.h>
#include <richedit.h>

#include <functional>
#include <map>
#include <memory>
#include <string>
#include <vector>

#pragma comment(linker, "/manifestdependency:\"type='win32' name='Microsoft.Windows.Common-Controls' version='6.0.0.0' processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*'\"")
