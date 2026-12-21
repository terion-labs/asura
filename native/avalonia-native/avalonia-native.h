#pragma once
#include "comimpl.h"
#include "noarc.h"
#include "stddef.h"
template<class T> struct MicroComImpl;
#ifndef MICROCOM_IMPL_BASE_DEFINED
#define MICROCOM_IMPL_BASE_DEFINED
// Non-virtual primary base for adapters, so they never take over the primary base of an interface (Itanium ABI)
template<class T> struct MicroComImplBase
{
    virtual ~MicroComImplBase() = default;
};
#endif
struct AvnSize;
struct AvnPixelSize;
struct AvnRect;
struct AvnVector;
struct AvnPoint;
struct AvnScreen;
struct AvnFramebuffer;
struct AvnColor;
struct AvnKeyEventInfo;
struct IAvaloniaNativeFactory;
struct IAvnString;
struct IAvnTopLevel;
struct IAvnWindowBase;
struct IAvnPopup;
struct IAvnWindow;
struct IAvnTopLevelEvents;
struct IAvnWindowBaseEvents;
struct IAvnWindowEvents;
struct IAvnTextInputMethodClient;
struct IAvnTextInputMethod;
struct IAvnMacOptions;
struct IAvnActionCallback;
struct IAvnPlatformThreadingInterfaceEvents;
struct IAvnLoopCancellation;
struct IAvnPlatformThreadingInterface;
struct IAvnSystemDialogEvents;
struct IAvnStorageProvider;
struct IAvnFilePickerFileTypes;
struct IAvnScreenEvents;
struct IAvnScreens;
struct IAvnClipboard;
struct IAvnClipboardDataSource;
struct IAvnClipboardDataItem;
struct IAvnClipboardDataValue;
struct IAvnCursor;
struct IAvnCursorFactory;
struct IAvnSoftwareRenderTarget;
struct IAvnGlDisplay;
struct IAvnGlContext;
struct IAvnGlSurfaceRenderTarget;
struct IAvnGlSurfaceRenderingSession;
struct IAvnMetalDisplay;
struct IAvnMetalDevice;
struct IAvnMetalRenderTarget;
struct IAvnMTLSharedEvent;
struct IAvnMetalTexture;
struct IAvnNativeObjectsMemoryManagement;
struct IAvnMetalRenderingSession;
struct IAvnTrayIcon;
struct IAvnMenu;
struct IAvnPredicateCallback;
struct IAvnMenuItem;
struct IAvnMenuEvents;
struct IAvnStringArray;
struct IAvnDndResultCallback;
struct IAvnGCHandleDeallocatorCallback;
struct IAvnDispatcher;
struct IAvnNativeControlHost;
struct IAvnNativeControlHostTopLevelAttachment;
struct IAvnApplicationEvents;
struct IAvnApplicationCommands;
struct IAvnAutomationPeer;
struct IAvnAutomationPeerArray;
struct IAvnAutomationNode;
struct IAvnPlatformSettings;
struct IAvnPlatformBehaviorInhibition;
struct IAvnPlatformRenderTimer;
enum AvnKey
{
    AvnKeyNone = 0,
    AvnKeyCancel = 1,
    AvnKeyBack = 2,
    AvnKeyTab = 3,
    AvnKeyLineFeed = 4,
    AvnKeyClear = 5,
    AvnKeyReturn = 6,
    AvnKeyEnter = 6,
    AvnKeyPause = 7,
    AvnKeyCapsLock = 8,
    AvnKeyCapital = 8,
    AvnKeyHangulMode = 9,
    AvnKeyKanaMode = 9,
    AvnKeyJunjaMode = 10,
    AvnKeyFinalMode = 11,
    AvnKeyKanjiMode = 12,
    AvnKeyHanjaMode = 12,
    AvnKeyEscape = 13,
    AvnKeyImeConvert = 14,
    AvnKeyImeNonConvert = 15,
    AvnKeyImeAccept = 16,
    AvnKeyImeModeChange = 17,
    AvnKeySpace = 18,
    AvnKeyPageUp = 19,
    AvnKeyPrior = 19,
    AvnKeyPageDown = 20,
    AvnKeyNext = 20,
    AvnKeyEnd = 21,
    AvnKeyHome = 22,
    AvnKeyLeft = 23,
    AvnKeyUp = 24,
    AvnKeyRight = 25,
    AvnKeyDown = 26,
    AvnKeySelect = 27,
    AvnKeyPrint = 28,
    AvnKeyExecute = 29,
    AvnKeySnapshot = 30,
    AvnKeyPrintScreen = 30,
    AvnKeyInsert = 31,
    AvnKeyDelete = 32,
    AvnKeyHelp = 33,
    AvnKeyD0 = 34,
    AvnKeyD1 = 35,
    AvnKeyD2 = 36,
    AvnKeyD3 = 37,
    AvnKeyD4 = 38,
    AvnKeyD5 = 39,
    AvnKeyD6 = 40,
    AvnKeyD7 = 41,
    AvnKeyD8 = 42,
    AvnKeyD9 = 43,
    AvnKeyA = 44,
    AvnKeyB = 45,
    AvnKeyC = 46,
    AvnKeyD = 47,
    AvnKeyE = 48,
    AvnKeyF = 49,
    AvnKeyG = 50,
    AvnKeyH = 51,
    AvnKeyI = 52,
    AvnKeyJ = 53,
    AvnKeyK = 54,
    AvnKeyL = 55,
    AvnKeyM = 56,
    AvnKeyN = 57,
    AvnKeyO = 58,
    AvnKeyP = 59,
    AvnKeyQ = 60,
    AvnKeyR = 61,
    AvnKeyS = 62,
    AvnKeyT = 63,
    AvnKeyU = 64,
    AvnKeyV = 65,
    AvnKeyW = 66,
    AvnKeyX = 67,
    AvnKeyY = 68,
    AvnKeyZ = 69,
    AvnKeyLWin = 70,
    AvnKeyRWin = 71,
    AvnKeyApps = 72,
    AvnKeySleep = 73,
    AvnKeyNumPad0 = 74,
    AvnKeyNumPad1 = 75,
    AvnKeyNumPad2 = 76,
    AvnKeyNumPad3 = 77,
    AvnKeyNumPad4 = 78,
    AvnKeyNumPad5 = 79,
    AvnKeyNumPad6 = 80,
    AvnKeyNumPad7 = 81,
    AvnKeyNumPad8 = 82,
    AvnKeyNumPad9 = 83,
    AvnKeyMultiply = 84,
    AvnKeyAdd = 85,
    AvnKeySeparator = 86,
    AvnKeySubtract = 87,
    AvnKeyDecimal = 88,
    AvnKeyDivide = 89,
    AvnKeyF1 = 90,
    AvnKeyF2 = 91,
    AvnKeyF3 = 92,
    AvnKeyF4 = 93,
    AvnKeyF5 = 94,
    AvnKeyF6 = 95,
    AvnKeyF7 = 96,
    AvnKeyF8 = 97,
    AvnKeyF9 = 98,
    AvnKeyF10 = 99,
    AvnKeyF11 = 100,
    AvnKeyF12 = 101,
    AvnKeyF13 = 102,
    AvnKeyF14 = 103,
    AvnKeyF15 = 104,
    AvnKeyF16 = 105,
    AvnKeyF17 = 106,
    AvnKeyF18 = 107,
    AvnKeyF19 = 108,
    AvnKeyF20 = 109,
    AvnKeyF21 = 110,
    AvnKeyF22 = 111,
    AvnKeyF23 = 112,
    AvnKeyF24 = 113,
    AvnKeyNumLock = 114,
    AvnKeyScroll = 115,
    AvnKeyLeftShift = 116,
    AvnKeyRightShift = 117,
    AvnKeyLeftCtrl = 118,
    AvnKeyRightCtrl = 119,
    AvnKeyLeftAlt = 120,
    AvnKeyRightAlt = 121,
    AvnKeyBrowserBack = 122,
    AvnKeyBrowserForward = 123,
    AvnKeyBrowserRefresh = 124,
    AvnKeyBrowserStop = 125,
    AvnKeyBrowserSearch = 126,
    AvnKeyBrowserFavorites = 127,
    AvnKeyBrowserHome = 128,
    AvnKeyVolumeMute = 129,
    AvnKeyVolumeDown = 130,
    AvnKeyVolumeUp = 131,
    AvnKeyMediaNextTrack = 132,
    AvnKeyMediaPreviousTrack = 133,
    AvnKeyMediaStop = 134,
    AvnKeyMediaPlayPause = 135,
    AvnKeyLaunchMail = 136,
    AvnKeySelectMedia = 137,
    AvnKeyLaunchApplication1 = 138,
    AvnKeyLaunchApplication2 = 139,
    AvnKeyOemSemicolon = 140,
    AvnKeyOem1 = 140,
    AvnKeyOemPlus = 141,
    AvnKeyOemComma = 142,
    AvnKeyOemMinus = 143,
    AvnKeyOemPeriod = 144,
    AvnKeyOemQuestion = 145,
    AvnKeyOem2 = 145,
    AvnKeyOemTilde = 146,
    AvnKeyOem3 = 146,
    AvnKeyAbntC1 = 147,
    AvnKeyAbntC2 = 148,
    AvnKeyOemOpenBrackets = 149,
    AvnKeyOem4 = 149,
    AvnKeyOemPipe = 150,
    AvnKeyOem5 = 150,
    AvnKeyOemCloseBrackets = 151,
    AvnKeyOem6 = 151,
    AvnKeyOemQuotes = 152,
    AvnKeyOem7 = 152,
    AvnKeyOem8 = 153,
    AvnKeyOemBackslash = 154,
    AvnKeyOem102 = 154,
    AvnKeyImeProcessed = 155,
    AvnKeySystem = 156,
    AvnKeyOemAttn = 157,
    AvnKeyDbeAlphanumeric = 157,
    AvnKeyOemFinish = 158,
    AvnKeyDbeKatakana = 158,
    AvnKeyDbeHiragana = 159,
    AvnKeyOemCopy = 159,
    AvnKeyDbeSbcsChar = 160,
    AvnKeyOemAuto = 160,
    AvnKeyDbeDbcsChar = 161,
    AvnKeyOemEnlw = 161,
    AvnKeyOemBackTab = 162,
    AvnKeyDbeRoman = 162,
    AvnKeyDbeNoRoman = 163,
    AvnKeyAttn = 163,
    AvnKeyCrSel = 164,
    AvnKeyDbeEnterWordRegisterMode = 164,
    AvnKeyExSel = 165,
    AvnKeyDbeEnterImeConfigureMode = 165,
    AvnKeyEraseEof = 166,
    AvnKeyDbeFlushString = 166,
    AvnKeyPlay = 167,
    AvnKeyDbeCodeInput = 167,
    AvnKeyDbeNoCodeInput = 168,
    AvnKeyZoom = 168,
    AvnKeyNoName = 169,
    AvnKeyDbeDetermineString = 169,
    AvnKeyDbeEnterDialogConversionMode = 170,
    AvnKeyPa1 = 170,
    AvnKeyOemClear = 171,
    AvnKeyDeadCharProcessed = 172,
    AvnKeyFnLeftArrow = 10001,
    AvnKeyFnRightArrow = 10002,
    AvnKeyFnUpArrow = 10003,
    AvnKeyFnDownArrow = 10004,
};
enum AvnPhysicalKey
{
    AvnPhysicalKeyNone = 0,
    AvnPhysicalKeyBackquote = 1,
    AvnPhysicalKeyBackslash = 2,
    AvnPhysicalKeyBracketLeft = 3,
    AvnPhysicalKeyBracketRight = 4,
    AvnPhysicalKeyComma = 5,
    AvnPhysicalKeyDigit0 = 6,
    AvnPhysicalKeyDigit1 = 7,
    AvnPhysicalKeyDigit2 = 8,
    AvnPhysicalKeyDigit3 = 9,
    AvnPhysicalKeyDigit4 = 10,
    AvnPhysicalKeyDigit5 = 11,
    AvnPhysicalKeyDigit6 = 12,
    AvnPhysicalKeyDigit7 = 13,
    AvnPhysicalKeyDigit8 = 14,
    AvnPhysicalKeyDigit9 = 15,
    AvnPhysicalKeyEqual = 16,
    AvnPhysicalKeyIntlBackslash = 17,
    AvnPhysicalKeyIntlRo = 18,
    AvnPhysicalKeyIntlYen = 19,
    AvnPhysicalKeyA = 20,
    AvnPhysicalKeyB = 21,
    AvnPhysicalKeyC = 22,
    AvnPhysicalKeyD = 23,
    AvnPhysicalKeyE = 24,
    AvnPhysicalKeyF = 25,
    AvnPhysicalKeyG = 26,
    AvnPhysicalKeyH = 27,
    AvnPhysicalKeyI = 28,
    AvnPhysicalKeyJ = 29,
    AvnPhysicalKeyK = 30,
    AvnPhysicalKeyL = 31,
    AvnPhysicalKeyM = 32,
    AvnPhysicalKeyN = 33,
    AvnPhysicalKeyO = 34,
    AvnPhysicalKeyP = 35,
    AvnPhysicalKeyQ = 36,
    AvnPhysicalKeyR = 37,
    AvnPhysicalKeyS = 38,
    AvnPhysicalKeyT = 39,
    AvnPhysicalKeyU = 40,
    AvnPhysicalKeyV = 41,
    AvnPhysicalKeyW = 42,
    AvnPhysicalKeyX = 43,
    AvnPhysicalKeyY = 44,
    AvnPhysicalKeyZ = 45,
    AvnPhysicalKeyMinus = 46,
    AvnPhysicalKeyPeriod = 47,
    AvnPhysicalKeyQuote = 48,
    AvnPhysicalKeySemicolon = 49,
    AvnPhysicalKeySlash = 50,
    AvnPhysicalKeyAltLeft = 51,
    AvnPhysicalKeyAltRight = 52,
    AvnPhysicalKeyBackspace = 53,
    AvnPhysicalKeyCapsLock = 54,
    AvnPhysicalKeyContextMenu = 55,
    AvnPhysicalKeyControlLeft = 56,
    AvnPhysicalKeyControlRight = 57,
    AvnPhysicalKeyEnter = 58,
    AvnPhysicalKeyMetaLeft = 59,
    AvnPhysicalKeyMetaRight = 60,
    AvnPhysicalKeyShiftLeft = 61,
    AvnPhysicalKeyShiftRight = 62,
    AvnPhysicalKeySpace = 63,
    AvnPhysicalKeyTab = 64,
    AvnPhysicalKeyConvert = 65,
    AvnPhysicalKeyKanaMode = 66,
    AvnPhysicalKeyLang1 = 67,
    AvnPhysicalKeyLang2 = 68,
    AvnPhysicalKeyLang3 = 69,
    AvnPhysicalKeyLang4 = 70,
    AvnPhysicalKeyLang5 = 71,
    AvnPhysicalKeyNonConvert = 72,
    AvnPhysicalKeyDelete = 73,
    AvnPhysicalKeyEnd = 74,
    AvnPhysicalKeyHelp = 75,
    AvnPhysicalKeyHome = 76,
    AvnPhysicalKeyInsert = 77,
    AvnPhysicalKeyPageDown = 78,
    AvnPhysicalKeyPageUp = 79,
    AvnPhysicalKeyArrowDown = 80,
    AvnPhysicalKeyArrowLeft = 81,
    AvnPhysicalKeyArrowRight = 82,
    AvnPhysicalKeyArrowUp = 83,
    AvnPhysicalKeyNumLock = 84,
    AvnPhysicalKeyNumPad0 = 85,
    AvnPhysicalKeyNumPad1 = 86,
    AvnPhysicalKeyNumPad2 = 87,
    AvnPhysicalKeyNumPad3 = 88,
    AvnPhysicalKeyNumPad4 = 89,
    AvnPhysicalKeyNumPad5 = 90,
    AvnPhysicalKeyNumPad6 = 91,
    AvnPhysicalKeyNumPad7 = 92,
    AvnPhysicalKeyNumPad8 = 93,
    AvnPhysicalKeyNumPad9 = 94,
    AvnPhysicalKeyNumPadAdd = 95,
    AvnPhysicalKeyNumPadClear = 96,
    AvnPhysicalKeyNumPadComma = 97,
    AvnPhysicalKeyNumPadDecimal = 98,
    AvnPhysicalKeyNumPadDivide = 99,
    AvnPhysicalKeyNumPadEnter = 100,
    AvnPhysicalKeyNumPadEqual = 101,
    AvnPhysicalKeyNumPadMultiply = 102,
    AvnPhysicalKeyNumPadParenLeft = 103,
    AvnPhysicalKeyNumPadParenRight = 104,
    AvnPhysicalKeyNumPadSubtract = 105,
    AvnPhysicalKeyEscape = 106,
    AvnPhysicalKeyF1 = 107,
    AvnPhysicalKeyF2 = 108,
    AvnPhysicalKeyF3 = 109,
    AvnPhysicalKeyF4 = 110,
    AvnPhysicalKeyF5 = 111,
    AvnPhysicalKeyF6 = 112,
    AvnPhysicalKeyF7 = 113,
    AvnPhysicalKeyF8 = 114,
    AvnPhysicalKeyF9 = 115,
    AvnPhysicalKeyF10 = 116,
    AvnPhysicalKeyF11 = 117,
    AvnPhysicalKeyF12 = 118,
    AvnPhysicalKeyF13 = 119,
    AvnPhysicalKeyF14 = 120,
    AvnPhysicalKeyF15 = 121,
    AvnPhysicalKeyF16 = 122,
    AvnPhysicalKeyF17 = 123,
    AvnPhysicalKeyF18 = 124,
    AvnPhysicalKeyF19 = 125,
    AvnPhysicalKeyF20 = 126,
    AvnPhysicalKeyF21 = 127,
    AvnPhysicalKeyF22 = 128,
    AvnPhysicalKeyF23 = 129,
    AvnPhysicalKeyF24 = 130,
    AvnPhysicalKeyPrintScreen = 131,
    AvnPhysicalKeyScrollLock = 132,
    AvnPhysicalKeyPause = 133,
    AvnPhysicalKeyBrowserBack = 134,
    AvnPhysicalKeyBrowserFavorites = 135,
    AvnPhysicalKeyBrowserForward = 136,
    AvnPhysicalKeyBrowserHome = 137,
    AvnPhysicalKeyBrowserRefresh = 138,
    AvnPhysicalKeyBrowserSearch = 139,
    AvnPhysicalKeyBrowserStop = 140,
    AvnPhysicalKeyEject = 141,
    AvnPhysicalKeyLaunchApp1 = 142,
    AvnPhysicalKeyLaunchApp2 = 143,
    AvnPhysicalKeyLaunchMail = 144,
    AvnPhysicalKeyMediaPlayPause = 145,
    AvnPhysicalKeyMediaSelect = 146,
    AvnPhysicalKeyMediaStop = 147,
    AvnPhysicalKeyMediaTrackNext = 148,
    AvnPhysicalKeyMediaTrackPrevious = 149,
    AvnPhysicalKeyPower = 150,
    AvnPhysicalKeySleep = 151,
    AvnPhysicalKeyAudioVolumeDown = 152,
    AvnPhysicalKeyAudioVolumeMute = 153,
    AvnPhysicalKeyAudioVolumeUp = 154,
    AvnPhysicalKeyWakeUp = 155,
    AvnPhysicalKeyAgain = 156,
    AvnPhysicalKeyCopy = 157,
    AvnPhysicalKeyCut = 158,
    AvnPhysicalKeyFind = 159,
    AvnPhysicalKeyOpen = 160,
    AvnPhysicalKeyPaste = 161,
    AvnPhysicalKeyProps = 162,
    AvnPhysicalKeySelect = 163,
    AvnPhysicalKeyUndo = 164,
};
enum SystemDecorations
{
    SystemDecorationsNone = 0,
    SystemDecorationsBorderOnly = 1,
    SystemDecorationsFull = 2,
};
enum AvnAutomationProperty
{
    AutomationPeer_AutomationId,
    AutomationPeer_BoundingRectangle,
    AutomationPeer_ClassName,
    AutomationPeer_Name,
    RangeValueProvider_Value,
    ValueProvider_Value,
    ToggleProvider_ToggleState,
    ExpandCollapseProvider_ExpandCollapseState,
    SelectionItemProvider_IsSelected,
    SelectionProvider_Selection,
    AutomationPeer_IsPassword,
};
enum AvnScreenOrientation
{
    UnknownOrientation,
    Landscape,
    Portrait,
    LandscapeFlipped,
    PortraitFlipped,
};
enum AvnPixelFormat
{
    kAvnRgb565,
    kAvnRgba8888,
    kAvnBgra8888,
};
enum AvnRawMouseEventType
{
    LeaveWindow,
    LeftButtonDown,
    LeftButtonUp,
    RightButtonDown,
    RightButtonUp,
    MiddleButtonDown,
    MiddleButtonUp,
    XButton1Down,
    XButton1Up,
    XButton2Down,
    XButton2Up,
    Move,
    Wheel,
    NonClientLeftButtonDown,
    TouchBegin,
    TouchUpdate,
    TouchEnd,
    TouchCancel,
    Magnify,
    Rotate,
    Swipe,
    SmartMagnify,
    QuickLook,
};
enum AvnGesturePhase
{
    AvnGesturePhaseNone,
    AvnGesturePhaseBegan,
    AvnGesturePhaseChanged,
    AvnGesturePhaseEnded,
    AvnGesturePhaseCancelled,
};
enum AvnRawKeyEventType
{
    KeyDown,
    KeyUp,
};
enum AvnInputModifiers
{
    AvnInputModifiersNone = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
    LeftMouseButton = 16,
    RightMouseButton = 32,
    MiddleMouseButton = 64,
    XButton1MouseButton = 128,
    XButton2MouseButton = 256,
};
enum class AvnDragDropEffects
{
    None = 0,
    Copy = 1,
    Move = 2,
    Link = 4,
};
enum class AvnDragEventType
{
    Enter,
    Over,
    Leave,
    Drop,
};
enum AvnWindowState
{
    Normal,
    Minimized,
    Maximized,
    FullScreen,
};
enum AvnStandardCursorType
{
    CursorArrow,
    CursorIbeam,
    CursorWait,
    CursorCross,
    CursorUpArrow,
    CursorSizeWestEast,
    CursorSizeNorthSouth,
    CursorSizeAll,
    CursorNo,
    CursorHand,
    CursorAppStarting,
    CursorHelp,
    CursorTopSide,
    CursorBottomSize,
    CursorLeftSide,
    CursorRightSide,
    CursorTopLeftCorner,
    CursorTopRightCorner,
    CursorBottomLeftCorner,
    CursorBottomRightCorner,
    CursorDragMove,
    CursorDragCopy,
    CursorDragLink,
    CursorNone,
};
enum AvnWindowEdge
{
    WindowEdgeNorthWest,
    WindowEdgeNorth,
    WindowEdgeNorthEast,
    WindowEdgeWest,
    WindowEdgeEast,
    WindowEdgeSouthWest,
    WindowEdgeSouth,
    WindowEdgeSouthEast,
};
enum AvnMenuItemToggleType
{
    None,
    CheckMark,
    Radio,
};
enum AvnPlatformResizeReason
{
    ResizeUnspecified,
    ResizeUser,
    ResizeApplication,
    ResizeLayout,
    ResizeDpiChange,
};
enum AvnAutomationControlType
{
    AutomationNone,
    AutomationButton,
    AutomationCalendar,
    AutomationCheckBox,
    AutomationComboBox,
    AutomationComboBoxItem,
    AutomationEdit,
    AutomationHyperlink,
    AutomationImage,
    AutomationListItem,
    AutomationList,
    AutomationMenu,
    AutomationMenuBar,
    AutomationMenuItem,
    AutomationProgressBar,
    AutomationRadioButton,
    AutomationScrollBar,
    AutomationSlider,
    AutomationSpinner,
    AutomationStatusBar,
    AutomationTab,
    AutomationTabItem,
    AutomationText,
    AutomationToolBar,
    AutomationToolTip,
    AutomationTree,
    AutomationTreeItem,
    AutomationCustom,
    AutomationGroup,
    AutomationThumb,
    AutomationDataGrid,
    AutomationDataItem,
    AutomationDocument,
    AutomationSplitButton,
    AutomationWindow,
    AutomationPane,
    AutomationHeader,
    AutomationHeaderItem,
    AutomationTable,
    AutomationTitleBar,
    AutomationSeparator,
    AutomationExpander,
    AutomationScrollViewer,
};
enum AvnLandmarkType
{
    LandmarkNone = -1,
    LandmarkBanner,
    LandmarkComplementary,
    LandmarkContentInfo,
    LandmarkRegion,
    LandmarkForm,
    LandmarkMain,
    LandmarkNavigation,
    LandmarkSearch,
};
enum AvnWindowTransparencyMode
{
    Opaque,
    Transparent,
    Blur,
};
enum AvnPlatformThemeVariant
{
    Light,
    Dark,
    HighContrastLight,
    HighContrastDark,
};
enum AvnPointerDeviceType
{
    Mouse,
    Pen,
};
enum AvnLiveSetting
{
    LiveSettingOff,
    LiveSettingPolite,
    LiveSettingAssertive,
};
enum AvnShutdownReply
{
    ShutdownReplyCancel,
    ShutdownReplyTerminateNow,
    ShutdownReplyDeferToManagedLoop,
};
struct AvnSize
{
    double Width;
    double Height;
};
struct AvnPixelSize
{
    int Width;
    int Height;
};
struct AvnRect
{
    double X;
    double Y;
    double Width;
    double Height;
};
struct AvnVector
{
    double X;
    double Y;
};
struct AvnPoint
{
    double X;
    double Y;
};
struct AvnScreen
{
    AvnRect Bounds;
    AvnRect WorkingArea;
    float Scaling;
    bool IsPrimary;
    AvnScreenOrientation Orientation;
};
struct AvnFramebuffer
{
    void* Data;
    int Width;
    int Height;
    int Stride;
    AvnVector Dpi;
    AvnPixelFormat PixelFormat;
};
struct AvnColor
{
    unsigned char Alpha;
    unsigned char Red;
    unsigned char Green;
    unsigned char Blue;
};
struct AvnKeyEventInfo
{
    bool HasConsumedModifiers;
    AvnInputModifiers ConsumedModifiers;
    bool HasNativeKeyCode;
    int NativeKeyCode;
    u_int64_t NativeModifiers;
};
COMINTERFACE(IAvaloniaNativeFactory, 809c652e, 7396, 11d2, 97, 71, 00, a0, c9, b4, d5, 0c) : IUnknown
{
    virtual HRESULT impl_Initialize (
        IAvnGCHandleDeallocatorCallback* deallocator,
        IAvnApplicationEvents* appCb,
        IAvnDispatcher* dispatcher
    ) = 0;
    HRESULT Initialize (
        const ComPtr<IAvnGCHandleDeallocatorCallback>& deallocator,
        const ComPtr<IAvnApplicationEvents>& appCb,
        const ComPtr<IAvnDispatcher>& dispatcher
    );
    virtual IAvnMacOptions* impl_GetMacOptions () = 0;
    ComPtr<IAvnMacOptions> GetMacOptions ();
    virtual HRESULT impl_CreateTopLevel (
        IAvnTopLevelEvents* cb,
        IAvnTopLevel** ppv
    ) = 0;
    HRESULT CreateTopLevel (
        const ComPtr<IAvnTopLevelEvents>& cb,
        ComPtr<IAvnTopLevel>& ppv
    );
    virtual HRESULT impl_CreateWindow (
        IAvnWindowEvents* cb,
        IAvnWindow** ppv
    ) = 0;
    HRESULT CreateWindow (
        const ComPtr<IAvnWindowEvents>& cb,
        ComPtr<IAvnWindow>& ppv
    );
    virtual HRESULT impl_CreatePopup (
        IAvnWindowEvents* cb,
        IAvnPopup** ppv
    ) = 0;
    HRESULT CreatePopup (
        const ComPtr<IAvnWindowEvents>& cb,
        ComPtr<IAvnPopup>& ppv
    );
    virtual HRESULT impl_CreatePlatformThreadingInterface (
        IAvnPlatformThreadingInterface** ppv
    ) = 0;
    HRESULT CreatePlatformThreadingInterface (
        ComPtr<IAvnPlatformThreadingInterface>& ppv
    );
    virtual HRESULT impl_CreateStorageProvider (
        IAvnStorageProvider** ppv
    ) = 0;
    HRESULT CreateStorageProvider (
        ComPtr<IAvnStorageProvider>& ppv
    );
    virtual HRESULT impl_CreateScreens (
        IAvnScreenEvents* cb,
        IAvnScreens** ppv
    ) = 0;
    HRESULT CreateScreens (
        const ComPtr<IAvnScreenEvents>& cb,
        ComPtr<IAvnScreens>& ppv
    );
    virtual HRESULT impl_CreateClipboard (
        IAvnClipboard** ppv
    ) = 0;
    HRESULT CreateClipboard (
        ComPtr<IAvnClipboard>& ppv
    );
    virtual HRESULT impl_CreateCursorFactory (
        IAvnCursorFactory** ppv
    ) = 0;
    HRESULT CreateCursorFactory (
        ComPtr<IAvnCursorFactory>& ppv
    );
    virtual HRESULT impl_ObtainGlDisplay (
        IAvnGlDisplay** ppv
    ) = 0;
    HRESULT ObtainGlDisplay (
        ComPtr<IAvnGlDisplay>& ppv
    );
    virtual HRESULT impl_ObtainMetalDisplay (
        IAvnMetalDisplay** ppv
    ) = 0;
    HRESULT ObtainMetalDisplay (
        ComPtr<IAvnMetalDisplay>& ppv
    );
    virtual HRESULT impl_SetAppMenu (
        IAvnMenu* menu
    ) = 0;
    HRESULT SetAppMenu (
        const ComPtr<IAvnMenu>& menu
    );
    virtual HRESULT impl_SetServicesMenu (
        IAvnMenu* menu
    ) = 0;
    HRESULT SetServicesMenu (
        const ComPtr<IAvnMenu>& menu
    );
    virtual HRESULT impl_CreateMenu (
        IAvnMenuEvents* cb,
        IAvnMenu** ppv
    ) = 0;
    HRESULT CreateMenu (
        const ComPtr<IAvnMenuEvents>& cb,
        ComPtr<IAvnMenu>& ppv
    );
    virtual HRESULT impl_CreateMenuItem (
        IAvnMenuItem** ppv
    ) = 0;
    HRESULT CreateMenuItem (
        ComPtr<IAvnMenuItem>& ppv
    );
    virtual HRESULT impl_CreateMenuItemSeparator (
        IAvnMenuItem** ppv
    ) = 0;
    HRESULT CreateMenuItemSeparator (
        ComPtr<IAvnMenuItem>& ppv
    );
    virtual HRESULT impl_CreateTrayIcon (
        IAvnTrayIcon** ppv
    ) = 0;
    HRESULT CreateTrayIcon (
        ComPtr<IAvnTrayIcon>& ppv
    );
    virtual HRESULT impl_CreateApplicationCommands (
        IAvnApplicationCommands** ppv
    ) = 0;
    HRESULT CreateApplicationCommands (
        ComPtr<IAvnApplicationCommands>& ppv
    );
    virtual HRESULT impl_CreatePlatformSettings (
        IAvnPlatformSettings** ppv
    ) = 0;
    HRESULT CreatePlatformSettings (
        ComPtr<IAvnPlatformSettings>& ppv
    );
    virtual HRESULT impl_CreatePlatformBehaviorInhibition (
        IAvnPlatformBehaviorInhibition** ppv
    ) = 0;
    HRESULT CreatePlatformBehaviorInhibition (
        ComPtr<IAvnPlatformBehaviorInhibition>& ppv
    );
    virtual HRESULT impl_CreatePlatformRenderTimer (
        IAvnPlatformRenderTimer** ppv
    ) = 0;
    HRESULT CreatePlatformRenderTimer (
        ComPtr<IAvnPlatformRenderTimer>& ppv
    );
    virtual HRESULT impl_ImportMTLSharedEvent (
        void* idMtlSharedEvent,
        IAvnMTLSharedEvent** ppv
    ) = 0;
    HRESULT ImportMTLSharedEvent (
        void* idMtlSharedEvent,
        ComPtr<IAvnMTLSharedEvent>& ppv
    );
    virtual HRESULT impl_CreateMemoryManagementHelper (
        IAvnNativeObjectsMemoryManagement** ppv
    ) = 0;
    HRESULT CreateMemoryManagementHelper (
        ComPtr<IAvnNativeObjectsMemoryManagement>& ppv
    );
    virtual HRESULT impl_SetDockMenu (
        IAvnMenu* menu
    ) = 0;
    HRESULT SetDockMenu (
        const ComPtr<IAvnMenu>& menu
    );
};
COMINTERFACE(IAvnString, 233e094f, 9b9f, 44a3, 9a, 6e, 69, 48, bb, dd, 9f, b1) : IUnknown
{
    virtual HRESULT impl_Pointer (
        void** retOut
    ) = 0;
    HRESULT Pointer (
        void** retOut
    );
    virtual HRESULT impl_Length (
        int* ret
    ) = 0;
    HRESULT Length (
        int* ret
    );
};
COMINTERFACE(IAvnTopLevel, e8cccd3e, e6dc, 430a, a0, b9, 2c, e7, d7, 92, 2d, e6) : IUnknown
{
    virtual HRESULT impl_GetClientSize (
        AvnSize* ret
    ) = 0;
    HRESULT GetClientSize (
        AvnSize* ret
    );
    virtual HRESULT impl_GetScaling (
        double* ret
    ) = 0;
    HRESULT GetScaling (
        double* ret
    );
    virtual HRESULT impl_Invalidate () = 0;
    HRESULT Invalidate ();
    virtual HRESULT impl_PointToClient (
        AvnPoint point,
        AvnPoint* ret
    ) = 0;
    HRESULT PointToClient (
        AvnPoint point,
        AvnPoint* ret
    );
    virtual HRESULT impl_PointToScreen (
        AvnPoint point,
        AvnPoint* ret
    ) = 0;
    HRESULT PointToScreen (
        AvnPoint point,
        AvnPoint* ret
    );
    virtual HRESULT impl_SetCursor (
        IAvnCursor* cursor
    ) = 0;
    HRESULT SetCursor (
        const ComPtr<IAvnCursor>& cursor
    );
    virtual HRESULT impl_CreateGlRenderTarget (
        IAvnGlContext* context,
        IAvnGlSurfaceRenderTarget** ret
    ) = 0;
    HRESULT CreateGlRenderTarget (
        const ComPtr<IAvnGlContext>& context,
        ComPtr<IAvnGlSurfaceRenderTarget>& ret
    );
    virtual HRESULT impl_CreateSoftwareRenderTarget (
        IAvnSoftwareRenderTarget** ret
    ) = 0;
    HRESULT CreateSoftwareRenderTarget (
        ComPtr<IAvnSoftwareRenderTarget>& ret
    );
    virtual HRESULT impl_CreateMetalRenderTarget (
        IAvnMetalDevice* device,
        IAvnMetalRenderTarget** ret
    ) = 0;
    HRESULT CreateMetalRenderTarget (
        const ComPtr<IAvnMetalDevice>& device,
        ComPtr<IAvnMetalRenderTarget>& ret
    );
    virtual HRESULT impl_ObtainNSViewHandle (
        void** retOut
    ) = 0;
    HRESULT ObtainNSViewHandle (
        void** retOut
    );
    virtual HRESULT impl_ObtainNSViewHandleRetained (
        void** retOut
    ) = 0;
    HRESULT ObtainNSViewHandleRetained (
        void** retOut
    );
    virtual HRESULT impl_CreateNativeControlHost (
        IAvnNativeControlHost** retOut
    ) = 0;
    HRESULT CreateNativeControlHost (
        ComPtr<IAvnNativeControlHost>& retOut
    );
    virtual HRESULT impl_GetInputMethod (
        IAvnTextInputMethod** ppv
    ) = 0;
    HRESULT GetInputMethod (
        ComPtr<IAvnTextInputMethod>& ppv
    );
    virtual HRESULT impl_SetTransparencyMode (
        AvnWindowTransparencyMode mode
    ) = 0;
    HRESULT SetTransparencyMode (
        AvnWindowTransparencyMode mode
    );
    virtual HRESULT impl_GetCurrentDisplayId (
        unsigned int* ret
    ) = 0;
    HRESULT GetCurrentDisplayId (
        unsigned int* ret
    );
    virtual HRESULT impl_BeginDragAndDropOperation (
        AvnDragDropEffects effects,
        AvnPoint point,
        IAvnClipboardDataSource* source,
        IAvnDndResultCallback* callback,
        void* sourceHandle
    ) = 0;
    HRESULT BeginDragAndDropOperation (
        AvnDragDropEffects effects,
        AvnPoint point,
        const ComPtr<IAvnClipboardDataSource>& source,
        const ComPtr<IAvnDndResultCallback>& callback,
        void* sourceHandle
    );
};
COMINTERFACE(IAvnWindowBase, e5aca675, 02b7, 4129, aa, 79, d6, e4, 17, 21, 0b, da) : virtual IAvnTopLevel
{
    virtual HRESULT impl_GetFrameSize (
        AvnSize* result
    ) = 0;
    HRESULT GetFrameSize (
        AvnSize* result
    );
    virtual HRESULT impl_SetFrameThemeVariant (
        AvnPlatformThemeVariant mode
    ) = 0;
    HRESULT SetFrameThemeVariant (
        AvnPlatformThemeVariant mode
    );
    virtual HRESULT impl_SetParent (
        IAvnWindowBase* parent
    ) = 0;
    HRESULT SetParent (
        const ComPtr<IAvnWindowBase>& parent
    );
    virtual HRESULT impl_Show (
        bool activate,
        bool isDialog
    ) = 0;
    HRESULT Show (
        bool activate,
        bool isDialog
    );
    virtual HRESULT impl_Hide () = 0;
    HRESULT Hide ();
    virtual HRESULT impl_Close () = 0;
    HRESULT Close ();
    virtual HRESULT impl_Activate () = 0;
    HRESULT Activate ();
    virtual HRESULT impl_SetMinMaxSize (
        AvnSize minSize,
        AvnSize maxSize
    ) = 0;
    HRESULT SetMinMaxSize (
        AvnSize minSize,
        AvnSize maxSize
    );
    virtual HRESULT impl_Resize (
        double width,
        double height,
        AvnPlatformResizeReason reason
    ) = 0;
    HRESULT Resize (
        double width,
        double height,
        AvnPlatformResizeReason reason
    );
    virtual HRESULT impl_BeginMoveDrag () = 0;
    HRESULT BeginMoveDrag ();
    virtual HRESULT impl_BeginResizeDrag (
        AvnWindowEdge edge
    ) = 0;
    HRESULT BeginResizeDrag (
        AvnWindowEdge edge
    );
    virtual HRESULT impl_GetPosition (
        AvnPoint* ret
    ) = 0;
    HRESULT GetPosition (
        AvnPoint* ret
    );
    virtual HRESULT impl_SetPosition (
        AvnPoint point
    ) = 0;
    HRESULT SetPosition (
        AvnPoint point
    );
    virtual HRESULT impl_SetTopMost (
        bool value
    ) = 0;
    HRESULT SetTopMost (
        bool value
    );
    virtual HRESULT impl_SetMainMenu (
        IAvnMenu* menu
    ) = 0;
    HRESULT SetMainMenu (
        const ComPtr<IAvnMenu>& menu
    );
    virtual HRESULT impl_ObtainNSWindowHandle (
        void** retOut
    ) = 0;
    HRESULT ObtainNSWindowHandle (
        void** retOut
    );
    virtual HRESULT impl_ObtainNSWindowHandleRetained (
        void** retOut
    ) = 0;
    HRESULT ObtainNSWindowHandleRetained (
        void** retOut
    );
};
COMINTERFACE(IAvnPopup, 83e588f3, 6981, 4e48, 9e, a0, e1, e5, 69, f7, 9a, 91) : virtual IAvnWindowBase
{
    virtual HRESULT impl_SetHitTestVisible (
        bool value
    ) = 0;
    HRESULT SetHitTestVisible (
        bool value
    );
};
COMINTERFACE(IAvnWindow, cab661de, 49d6, 4ead, b5, 9c, ea, c9, b2, b6, c2, 8d) : virtual IAvnWindowBase
{
    virtual HRESULT impl_SetEnabled (
        bool enable
    ) = 0;
    HRESULT SetEnabled (
        bool enable
    );
    virtual HRESULT impl_SetCanResize (
        bool value
    ) = 0;
    HRESULT SetCanResize (
        bool value
    );
    virtual HRESULT impl_SetCanMinimize (
        bool value
    ) = 0;
    HRESULT SetCanMinimize (
        bool value
    );
    virtual HRESULT impl_SetCanMaximize (
        bool value
    ) = 0;
    HRESULT SetCanMaximize (
        bool value
    );
    virtual HRESULT impl_SetDecorations (
        SystemDecorations value
    ) = 0;
    HRESULT SetDecorations (
        SystemDecorations value
    );
    virtual HRESULT impl_SetTitle (
        char* utf8Title
    ) = 0;
    HRESULT SetTitle (
        char* utf8Title
    );
    virtual HRESULT impl_SetTitleBarColor (
        AvnColor color
    ) = 0;
    HRESULT SetTitleBarColor (
        AvnColor color
    );
    virtual HRESULT impl_SetWindowState (
        AvnWindowState state
    ) = 0;
    HRESULT SetWindowState (
        AvnWindowState state
    );
    virtual HRESULT impl_GetWindowState (
        AvnWindowState* ret
    ) = 0;
    HRESULT GetWindowState (
        AvnWindowState* ret
    );
    virtual HRESULT impl_TakeFocusFromChildren () = 0;
    HRESULT TakeFocusFromChildren ();
    virtual HRESULT impl_SetExtendClientArea (
        bool enable
    ) = 0;
    HRESULT SetExtendClientArea (
        bool enable
    );
    virtual HRESULT impl_GetExtendTitleBarHeight (
        double* ret
    ) = 0;
    HRESULT GetExtendTitleBarHeight (
        double* ret
    );
    virtual HRESULT impl_SetExtendTitleBarHeight (
        double value
    ) = 0;
    HRESULT SetExtendTitleBarHeight (
        double value
    );
    virtual HRESULT impl_GetWindowZOrder (
        long* ret
    ) = 0;
    HRESULT GetWindowZOrder (
        long* ret
    );
};
COMINTERFACE(IAvnTopLevelEvents, fda9c1b3, 69e0, 43d7, 94, 59, 8c, c9, 7c, b4, 1f, 6a) : IUnknown
{
    virtual void impl_Closed () = 0;
    void Closed ();
    virtual HRESULT impl_Paint () = 0;
    HRESULT Paint ();
    virtual void impl_Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    ) = 0;
    void Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    );
    virtual void impl_RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    ) = 0;
    void RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    );
    virtual bool impl_RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        IAvnString* keyText,
        IAvnString* alternateKeyText,
        AvnKeyEventInfo info
    ) = 0;
    bool RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        const ComPtr<IAvnString>& keyText,
        const ComPtr<IAvnString>& alternateKeyText,
        AvnKeyEventInfo info
    );
    virtual bool impl_RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    ) = 0;
    bool RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    );
    virtual void impl_ScalingChanged (
        double scaling
    ) = 0;
    void ScalingChanged (
        double scaling
    );
    virtual void impl_LostFocus () = 0;
    void LostFocus ();
    virtual IAvnAutomationPeer* impl_GetAutomationPeer () = 0;
    ComPtr<IAvnAutomationPeer> GetAutomationPeer ();
    virtual AvnDragDropEffects impl_DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        IAvnClipboard* clipboard,
        void* dataTransferHandle
    ) = 0;
    AvnDragDropEffects DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        const ComPtr<IAvnClipboard>& clipboard,
        void* dataTransferHandle
    );
};
COMINTERFACE(IAvnWindowBaseEvents, 939b6599, 40a8, 4710, a4, c8, 5d, 72, d8, f1, 74, fb) : IAvnTopLevelEvents
{
    virtual void impl_Activated () = 0;
    void Activated ();
    virtual void impl_Deactivated () = 0;
    void Deactivated ();
    virtual void impl_PositionChanged (
        AvnPoint position
    ) = 0;
    void PositionChanged (
        AvnPoint position
    );
};
COMINTERFACE(IAvnWindowEvents, 1ae178ee, 1fcc, 447f, b6, dd, b7, bb, 72, 7f, 93, 4c) : IAvnWindowBaseEvents
{
    virtual bool impl_Closing () = 0;
    bool Closing ();
    virtual void impl_WindowStateChanged (
        AvnWindowState state
    ) = 0;
    void WindowStateChanged (
        AvnWindowState state
    );
    virtual void impl_GotInputWhenDisabled () = 0;
    void GotInputWhenDisabled ();
};
COMINTERFACE(IAvnTextInputMethodClient, f2079145, a2d9, 42b8, a8, 5e, 27, 32, e3, c2, b0, 55) : IUnknown
{
    virtual void impl_SetPreeditText (
        char* preeditText
    ) = 0;
    void SetPreeditText (
        char* preeditText
    );
    virtual void impl_SelectInSurroundingText (
        int start,
        int end
    ) = 0;
    void SelectInSurroundingText (
        int start,
        int end
    );
};
COMINTERFACE(IAvnTextInputMethod, 1382a29f, e260, 4c7a, b8, 3f, c9, 9f, c7, 2e, 27, c2) : IUnknown
{
    virtual HRESULT impl_SetClient (
        IAvnTextInputMethodClient* client
    ) = 0;
    HRESULT SetClient (
        const ComPtr<IAvnTextInputMethodClient>& client
    );
    virtual void impl_Reset () = 0;
    void Reset ();
    virtual void impl_SetCursorRect (
        AvnRect rect
    ) = 0;
    void SetCursorRect (
        AvnRect rect
    );
    virtual void impl_SetSurroundingText (
        char* text,
        int start,
        int end
    ) = 0;
    void SetSurroundingText (
        char* text,
        int start,
        int end
    );
    virtual void impl_SetSelectionInSurroundingText (
        int start,
        int end
    ) = 0;
    void SetSelectionInSurroundingText (
        int start,
        int end
    );
};
COMINTERFACE(IAvnMacOptions, e34ae0f8, 18b4, 48a3, b0, 9d, 2e, 6b, 19, a3, cf, 5e) : IUnknown
{
    virtual HRESULT impl_SetShowInDock (
        int show
    ) = 0;
    HRESULT SetShowInDock (
        int show
    );
    virtual HRESULT impl_SetApplicationTitle (
        char* utf8string
    ) = 0;
    HRESULT SetApplicationTitle (
        char* utf8string
    );
    virtual HRESULT impl_SetDisableSetProcessName (
        int disable
    ) = 0;
    HRESULT SetDisableSetProcessName (
        int disable
    );
    virtual HRESULT impl_SetDisableAppDelegate (
        int disable
    ) = 0;
    HRESULT SetDisableAppDelegate (
        int disable
    );
};
COMINTERFACE(IAvnActionCallback, 04c1b049, 1f43, 418a, 91, 59, ca, e6, 27, ec, 13, 67) : IUnknown
{
    virtual void impl_Run () = 0;
    void Run ();
};
COMINTERFACE(IAvnPlatformThreadingInterfaceEvents, 6df4d2db, 0b80, 4f59, ad, 88, 0b, aa, 5e, 21, eb, 14) : IUnknown
{
    virtual void impl_Signaled () = 0;
    void Signaled ();
    virtual void impl_Timer () = 0;
    void Timer ();
    virtual void impl_ReadyForBackgroundProcessing () = 0;
    void ReadyForBackgroundProcessing ();
};
COMINTERFACE(IAvnLoopCancellation, 97330f88, c22b, 4a8e, a1, 30, 20, 15, 20, 09, 1b, 01) : IUnknown
{
    virtual void impl_Cancel () = 0;
    void Cancel ();
};
COMINTERFACE(IAvnPlatformThreadingInterface, fbc06f3d, 7860, 42df, 83, fd, 53, c4, b0, 2d, d9, c3) : IUnknown
{
    virtual bool impl_GetCurrentThreadIsLoopThread () = 0;
    bool GetCurrentThreadIsLoopThread ();
    virtual void impl_SetEvents (
        IAvnPlatformThreadingInterfaceEvents* cb
    ) = 0;
    void SetEvents (
        const ComPtr<IAvnPlatformThreadingInterfaceEvents>& cb
    );
    virtual IAvnLoopCancellation* impl_CreateLoopCancellation () = 0;
    ComPtr<IAvnLoopCancellation> CreateLoopCancellation ();
    virtual void impl_RunLoop (
        IAvnLoopCancellation* cancel
    ) = 0;
    void RunLoop (
        const ComPtr<IAvnLoopCancellation>& cancel
    );
    virtual void impl_Signal () = 0;
    void Signal ();
    virtual void impl_UpdateTimer (
        int ms
    ) = 0;
    void UpdateTimer (
        int ms
    );
    virtual void impl_RequestBackgroundProcessing () = 0;
    void RequestBackgroundProcessing ();
};
COMINTERFACE(IAvnSystemDialogEvents, 6c621a6e, e4c1, 4ae3, 97, 49, 83, ee, ef, fa, 09, b6) : IUnknown
{
    virtual void impl_OnCompleted (
        IAvnStringArray* array
    ) = 0;
    void OnCompleted (
        const ComPtr<IAvnStringArray>& array
    );
    virtual void impl_OnCompletedWithFilter (
        IAvnStringArray* array,
        int selectedFilterIndex
    ) = 0;
    void OnCompletedWithFilter (
        const ComPtr<IAvnStringArray>& array,
        int selectedFilterIndex
    );
};
COMINTERFACE(IAvnStorageProvider, 4d7a47db, a944, 4061, ab, e7, 62, cb, 6a, a0, ff, d5) : IUnknown
{
    virtual void impl_SelectFolderDialog (
        IAvnTopLevel* parentTopLevel,
        IAvnSystemDialogEvents* events,
        bool allowMultiple,
        const char* title,
        const char* initialPath
    ) = 0;
    void SelectFolderDialog (
        const ComPtr<IAvnTopLevel>& parentTopLevel,
        const ComPtr<IAvnSystemDialogEvents>& events,
        bool allowMultiple,
        const char* title,
        const char* initialPath
    );
    virtual void impl_OpenFileDialog (
        IAvnTopLevel* parentTopLevel,
        IAvnSystemDialogEvents* events,
        bool allowMultiple,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        IAvnFilePickerFileTypes* filters
    ) = 0;
    void OpenFileDialog (
        const ComPtr<IAvnTopLevel>& parentTopLevel,
        const ComPtr<IAvnSystemDialogEvents>& events,
        bool allowMultiple,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        const ComPtr<IAvnFilePickerFileTypes>& filters
    );
    virtual void impl_SaveFileDialog (
        IAvnTopLevel* parentTopLevel,
        IAvnSystemDialogEvents* events,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        IAvnFilePickerFileTypes* filters
    ) = 0;
    void SaveFileDialog (
        const ComPtr<IAvnTopLevel>& parentTopLevel,
        const ComPtr<IAvnSystemDialogEvents>& events,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        const ComPtr<IAvnFilePickerFileTypes>& filters
    );
    virtual HRESULT impl_SaveBookmarkToBytes (
        IAvnString* fileUri,
        void** err,
        IAvnString** ppv
    ) = 0;
    HRESULT SaveBookmarkToBytes (
        const ComPtr<IAvnString>& fileUri,
        void** err,
        ComPtr<IAvnString>& ppv
    );
    virtual HRESULT impl_ReadBookmarkFromBytes (
        void* ptr,
        int len,
        IAvnString** ppv
    ) = 0;
    HRESULT ReadBookmarkFromBytes (
        void* ptr,
        int len,
        ComPtr<IAvnString>& ppv
    );
    virtual void impl_ReleaseBookmark (
        IAvnString* fileUri
    ) = 0;
    void ReleaseBookmark (
        const ComPtr<IAvnString>& fileUri
    );
    virtual bool impl_OpenSecurityScope (
        IAvnString* fileUri
    ) = 0;
    bool OpenSecurityScope (
        const ComPtr<IAvnString>& fileUri
    );
    virtual void impl_CloseSecurityScope (
        IAvnString* fileUri
    ) = 0;
    void CloseSecurityScope (
        const ComPtr<IAvnString>& fileUri
    );
    virtual HRESULT impl_TryResolveFileReferenceUri (
        IAvnString* fileUri,
        IAvnString** ret
    ) = 0;
    HRESULT TryResolveFileReferenceUri (
        const ComPtr<IAvnString>& fileUri,
        ComPtr<IAvnString>& ret
    );
};
COMINTERFACE(IAvnFilePickerFileTypes, 4d7ab7db, a111, 406f, ab, eb, 11, cb, 6a, a0, 33, d5) : IUnknown
{
    virtual int impl_GetCount () = 0;
    int GetCount ();
    virtual bool impl_IsDefaultType (
        int index
    ) = 0;
    bool IsDefaultType (
        int index
    );
    virtual bool impl_IsAnyType (
        int index
    ) = 0;
    bool IsAnyType (
        int index
    );
    virtual IAvnString* impl_GetName (
        int index
    ) = 0;
    ComPtr<IAvnString> GetName (
        int index
    );
    virtual HRESULT impl_GetPatterns (
        int index,
        IAvnStringArray** ppv
    ) = 0;
    HRESULT GetPatterns (
        int index,
        ComPtr<IAvnStringArray>& ppv
    );
    virtual HRESULT impl_GetExtensions (
        int index,
        IAvnStringArray** ppv
    ) = 0;
    HRESULT GetExtensions (
        int index,
        ComPtr<IAvnStringArray>& ppv
    );
    virtual HRESULT impl_GetMimeTypes (
        int index,
        IAvnStringArray** ppv
    ) = 0;
    HRESULT GetMimeTypes (
        int index,
        ComPtr<IAvnStringArray>& ppv
    );
    virtual HRESULT impl_GetAppleUniformTypeIdentifiers (
        int index,
        IAvnStringArray** ppv
    ) = 0;
    HRESULT GetAppleUniformTypeIdentifiers (
        int index,
        ComPtr<IAvnStringArray>& ppv
    );
};
COMINTERFACE(IAvnScreenEvents, 424b1bd4, a111, 4987, bf, d0, 9d, 64, 21, 54, b1, b3) : IUnknown
{
    virtual HRESULT impl_OnChanged () = 0;
    HRESULT OnChanged ();
};
COMINTERFACE(IAvnScreens, 9a52bc7a, d8c7, 4230, 8d, 34, 70, 4a, 0b, 70, a9, 33) : IUnknown
{
    virtual HRESULT impl_GetScreenIds (
        unsigned int* ptrFirstResult,
        int* ret
    ) = 0;
    HRESULT GetScreenIds (
        unsigned int* ptrFirstResult,
        int* ret
    );
    virtual HRESULT impl_GetScreen (
        unsigned int screenId,
        void** localizedName,
        AvnScreen* ret
    ) = 0;
    HRESULT GetScreen (
        unsigned int screenId,
        void** localizedName,
        AvnScreen* ret
    );
};
COMINTERFACE(IAvnClipboard, 792b1bd4, 76cc, 46ea, bf, d0, 9d, 64, 21, 54, b1, b3) : IUnknown
{
    virtual HRESULT impl_GetFormats (
        int64_t changeCount,
        IAvnStringArray** ret
    ) = 0;
    HRESULT GetFormats (
        int64_t changeCount,
        ComPtr<IAvnStringArray>& ret
    );
    virtual HRESULT impl_GetItemCount (
        int64_t changeCount,
        int* ret
    ) = 0;
    HRESULT GetItemCount (
        int64_t changeCount,
        int* ret
    );
    virtual HRESULT impl_GetItemFormats (
        int index,
        int64_t changeCount,
        IAvnStringArray** ret
    ) = 0;
    HRESULT GetItemFormats (
        int index,
        int64_t changeCount,
        ComPtr<IAvnStringArray>& ret
    );
    virtual HRESULT impl_GetItemValueAsString (
        int index,
        int64_t changeCount,
        const char* format,
        IAvnString** ret
    ) = 0;
    HRESULT GetItemValueAsString (
        int index,
        int64_t changeCount,
        const char* format,
        ComPtr<IAvnString>& ret
    );
    virtual HRESULT impl_GetItemValueAsBytes (
        int index,
        int64_t changeCount,
        const char* format,
        IAvnString** ret
    ) = 0;
    HRESULT GetItemValueAsBytes (
        int index,
        int64_t changeCount,
        const char* format,
        ComPtr<IAvnString>& ret
    );
    virtual HRESULT impl_Clear (
        int64_t* ret
    ) = 0;
    HRESULT Clear (
        int64_t* ret
    );
    virtual HRESULT impl_GetChangeCount (
        int64_t* ret
    ) = 0;
    HRESULT GetChangeCount (
        int64_t* ret
    );
    virtual HRESULT impl_SetData (
        IAvnClipboardDataSource* dataSource
    ) = 0;
    HRESULT SetData (
        const ComPtr<IAvnClipboardDataSource>& dataSource
    );
    virtual bool impl_IsTextFormat (
        const char* format
    ) = 0;
    bool IsTextFormat (
        const char* format
    );
};
COMINTERFACE(IAvnClipboardDataSource, 10b39f02, efcb, 428b, be, e5, a0, b0, 12, c1, fb, 7d) : IUnknown
{
    virtual int impl_GetItemCount () = 0;
    int GetItemCount ();
    virtual HRESULT impl_GetItem (
        int index,
        IAvnClipboardDataItem** ppv
    ) = 0;
    HRESULT GetItem (
        int index,
        ComPtr<IAvnClipboardDataItem>& ppv
    );
};
COMINTERFACE(IAvnClipboardDataItem, e40f36d9, 69f4, 45fd, 9c, a2, 6e, 64, e8, 0f, eb, 6d) : IUnknown
{
    virtual HRESULT impl_ProvideFormats (
        IAvnStringArray** ppv
    ) = 0;
    HRESULT ProvideFormats (
        ComPtr<IAvnStringArray>& ppv
    );
    virtual HRESULT impl_GetValue (
        const char* format,
        IAvnClipboardDataValue** ppv
    ) = 0;
    HRESULT GetValue (
        const char* format,
        ComPtr<IAvnClipboardDataValue>& ppv
    );
};
COMINTERFACE(IAvnClipboardDataValue, e97f24f6, 1c84, 4d95, 8f, fe, 5b, 2c, 72, e0, 16, ed) : IUnknown
{
    virtual bool impl_IsString () = 0;
    bool IsString ();
    virtual IAvnString* impl_AsString () = 0;
    ComPtr<IAvnString> AsString ();
    virtual long impl_GetByteLength () = 0;
    long GetByteLength ();
    virtual void impl_CopyBytesTo (
        void* buffer
    ) = 0;
    void CopyBytesTo (
        void* buffer
    );
};
COMINTERFACE(IAvnCursor, 3f998545, f027, 4d4d, bd, 2a, 1a, 80, 92, 6d, 98, 4e) : IUnknown
{
};
COMINTERFACE(IAvnCursorFactory, 51ecfb12, c427, 4757, a2, c9, 15, 96, bf, ce, 53, ef) : IUnknown
{
    virtual HRESULT impl_GetCursor (
        AvnStandardCursorType cursorType,
        IAvnCursor** retOut
    ) = 0;
    HRESULT GetCursor (
        AvnStandardCursorType cursorType,
        ComPtr<IAvnCursor>& retOut
    );
    virtual HRESULT impl_CreateCustomCursor (
        void* bitmapData,
        size_t length,
        AvnPixelSize hotPixel,
        IAvnCursor** retOut
    ) = 0;
    HRESULT CreateCustomCursor (
        void* bitmapData,
        size_t length,
        AvnPixelSize hotPixel,
        ComPtr<IAvnCursor>& retOut
    );
};
COMINTERFACE(IAvnSoftwareRenderTarget, 931062d2, 5bc8, 4062, 85, 88, 83, dd, 8d, eb, 99, c2) : IUnknown
{
    virtual HRESULT impl_SetFrame (
        AvnFramebuffer* fb
    ) = 0;
    HRESULT SetFrame (
        AvnFramebuffer* fb
    );
};
COMINTERFACE(IAvnGlDisplay, 60452465, 8616, 40af, bc, 00, 04, 2e, 69, 82, 8c, e7) : IUnknown
{
    virtual HRESULT impl_CreateContext (
        IAvnGlContext* share,
        IAvnGlContext** ppv
    ) = 0;
    HRESULT CreateContext (
        const ComPtr<IAvnGlContext>& share,
        ComPtr<IAvnGlContext>& ppv
    );
    virtual void impl_LegacyClearCurrentContext () = 0;
    void LegacyClearCurrentContext ();
    virtual HRESULT impl_WrapContext (
        void* native,
        IAvnGlContext** ppv
    ) = 0;
    HRESULT WrapContext (
        void* native,
        ComPtr<IAvnGlContext>& ppv
    );
    virtual void* impl_GetProcAddress (
        char* proc
    ) = 0;
    void* GetProcAddress (
        char* proc
    );
};
COMINTERFACE(IAvnGlContext, 78c5711e, 2a98, 40d2, ba, c4, 0c, c9, a4, 9d, c4, f3) : IUnknown
{
    virtual HRESULT impl_MakeCurrent (
        IUnknown** ppv
    ) = 0;
    HRESULT MakeCurrent (
        ComPtr<IUnknown>& ppv
    );
    virtual HRESULT impl_LegacyMakeCurrent () = 0;
    HRESULT LegacyMakeCurrent ();
    virtual int impl_GetSampleCount () = 0;
    int GetSampleCount ();
    virtual int impl_GetStencilSize () = 0;
    int GetStencilSize ();
    virtual void* impl_GetNativeHandle () = 0;
    void* GetNativeHandle ();
    virtual int impl_texImageIOSurface2D (
        int target,
        int internal_format,
        int width,
        int height,
        int format,
        int type,
        void* ioSurface,
        int plane
    ) = 0;
    int texImageIOSurface2D (
        int target,
        int internal_format,
        int width,
        int height,
        int format,
        int type,
        void* ioSurface,
        int plane
    );
    virtual bool impl_GetIOKitRegistryId (
        uint64_t* value
    ) = 0;
    bool GetIOKitRegistryId (
        uint64_t* value
    );
};
COMINTERFACE(IAvnGlSurfaceRenderTarget, 931062d2, 5bc8, 4062, 85, 88, 83, dd, 8d, eb, 99, c2) : IUnknown
{
    virtual HRESULT impl_BeginDrawing (
        IAvnGlSurfaceRenderingSession** ret
    ) = 0;
    HRESULT BeginDrawing (
        ComPtr<IAvnGlSurfaceRenderingSession>& ret
    );
};
COMINTERFACE(IAvnGlSurfaceRenderingSession, e625b406, f04c, 484e, 94, 6a, 4a, bd, 2c, 60, 15, ad) : IUnknown
{
    virtual HRESULT impl_GetPixelSize (
        AvnPixelSize* ret
    ) = 0;
    HRESULT GetPixelSize (
        AvnPixelSize* ret
    );
    virtual HRESULT impl_GetScaling (
        double* ret
    ) = 0;
    HRESULT GetScaling (
        double* ret
    );
};
COMINTERFACE(IAvnMetalDisplay, da291767, 4db3, 4598, 89, 3d, 09, ec, aa, 23, 89, 3f) : IUnknown
{
    virtual HRESULT impl_CreateDevice (
        IAvnMetalDevice** ret
    ) = 0;
    HRESULT CreateDevice (
        ComPtr<IAvnMetalDevice>& ret
    );
};
COMINTERFACE(IAvnMetalDevice, 969fa914, b74a, 4c9f, 87, 25, 51, 60, dc, 63, 57, 9e) : IUnknown
{
    virtual void* impl_GetDevice () = 0;
    void* GetDevice ();
    virtual void* impl_GetQueue () = 0;
    void* GetQueue ();
    virtual bool impl_GetIOKitRegistryId (
        uint64_t* value
    ) = 0;
    bool GetIOKitRegistryId (
        uint64_t* value
    );
    virtual HRESULT impl_ImportIOSurface (
        void* handle,
        AvnPixelFormat pixelFormat,
        IAvnMetalTexture** ppv
    ) = 0;
    HRESULT ImportIOSurface (
        void* handle,
        AvnPixelFormat pixelFormat,
        ComPtr<IAvnMetalTexture>& ppv
    );
    virtual HRESULT impl_ImportSharedEvent (
        void* mtlSharedEventInstance,
        IAvnMTLSharedEvent** ppv
    ) = 0;
    HRESULT ImportSharedEvent (
        void* mtlSharedEventInstance,
        ComPtr<IAvnMTLSharedEvent>& ppv
    );
    virtual HRESULT impl_SubmitWait (
        IAvnMTLSharedEvent* ev,
        uint64_t value
    ) = 0;
    HRESULT SubmitWait (
        const ComPtr<IAvnMTLSharedEvent>& ev,
        uint64_t value
    );
    virtual HRESULT impl_SubmitSignal (
        IAvnMTLSharedEvent* ev,
        uint64_t value
    ) = 0;
    HRESULT SubmitSignal (
        const ComPtr<IAvnMTLSharedEvent>& ev,
        uint64_t value
    );
};
COMINTERFACE(IAvnMetalRenderTarget, f1306b71, eca0, 426e, 87, 00, 10, 51, 92, 69, 3b, 1a) : IUnknown
{
    virtual HRESULT impl_BeginDrawing (
        AvnPixelSize size,
        double scaling,
        IAvnMetalRenderingSession** ret
    ) = 0;
    HRESULT BeginDrawing (
        AvnPixelSize size,
        double scaling,
        ComPtr<IAvnMetalRenderingSession>& ret
    );
    virtual bool impl_IsReady () = 0;
    bool IsReady ();
};
COMINTERFACE(IAvnMTLSharedEvent, a1f4fcde, 9152, 48bd, bf, 8a, b1, b6, 51, 13, 4a, 69) : IUnknown
{
    virtual void* impl_GetNativeHandle () = 0;
    void* GetNativeHandle ();
    virtual bool impl_Wait (
        uint64_t value,
        uint64_t timeoutMS
    ) = 0;
    bool Wait (
        uint64_t value,
        uint64_t timeoutMS
    );
    virtual void impl_SetSignaledValue (
        uint64_t value
    ) = 0;
    void SetSignaledValue (
        uint64_t value
    );
    virtual uint64_t impl_GetSignaledValue () = 0;
    uint64_t GetSignaledValue ();
};
COMINTERFACE(IAvnMetalTexture, 722aad20, a87b, 4ce5, b5, 0f, f0, 5c, fa, 4c, da, 39) : IUnknown
{
    virtual void* impl_GetNativeHandle () = 0;
    void* GetNativeHandle ();
    virtual int impl_GetWidth () = 0;
    int GetWidth ();
    virtual int impl_GetHeight () = 0;
    int GetHeight ();
    virtual int impl_GetSampleCount () = 0;
    int GetSampleCount ();
};
COMINTERFACE(IAvnNativeObjectsMemoryManagement, 74027aa2, 5262, 45a5, a7, 4a, 5a, 53, 37, 3d, cc, 17) : IUnknown
{
    virtual void impl_RetainNSObject (
        void* obj
    ) = 0;
    void RetainNSObject (
        void* obj
    );
    virtual void impl_ReleaseNSObject (
        void* obj
    ) = 0;
    void ReleaseNSObject (
        void* obj
    );
    virtual uint64_t impl_GetRetainCountForNSObject (
        void* obj
    ) = 0;
    uint64_t GetRetainCountForNSObject (
        void* obj
    );
    virtual void impl_RetainCFObject (
        void* obj
    ) = 0;
    void RetainCFObject (
        void* obj
    );
    virtual void impl_ReleaseCFObject (
        void* obj
    ) = 0;
    void ReleaseCFObject (
        void* obj
    );
    virtual int64_t impl_GetRetainCountForCFObject (
        void* obj
    ) = 0;
    int64_t GetRetainCountForCFObject (
        void* obj
    );
};
COMINTERFACE(IAvnMetalRenderingSession, e625b406, f04c, 484e, 94, 6a, 4a, bd, 2c, 60, 15, ad) : IUnknown
{
    virtual HRESULT impl_GetPixelSize (
        AvnPixelSize* ret
    ) = 0;
    HRESULT GetPixelSize (
        AvnPixelSize* ret
    );
    virtual double impl_GetScaling () = 0;
    double GetScaling ();
    virtual void* impl_GetTexture () = 0;
    void* GetTexture ();
};
COMINTERFACE(IAvnTrayIcon, 60992d19, 38f0, 4141, a0, a9, 76, ac, 30, 38, 01, f3) : IUnknown
{
    virtual HRESULT impl_SetIcon (
        void* data,
        size_t length
    ) = 0;
    HRESULT SetIcon (
        void* data,
        size_t length
    );
    virtual HRESULT impl_SetMenu (
        IAvnMenu* menu
    ) = 0;
    HRESULT SetMenu (
        const ComPtr<IAvnMenu>& menu
    );
    virtual HRESULT impl_SetIsVisible (
        bool isVisible
    ) = 0;
    HRESULT SetIsVisible (
        bool isVisible
    );
    virtual HRESULT impl_SetToolTipText (
        char* text
    ) = 0;
    HRESULT SetToolTipText (
        char* text
    );
    virtual HRESULT impl_SetIsTemplateIcon (
        bool text
    ) = 0;
    HRESULT SetIsTemplateIcon (
        bool text
    );
};
COMINTERFACE(IAvnMenu, a7724dc1, cf6b, 4fa8, 9d, 23, 22, 8b, f2, 59, 3e, dc) : IUnknown
{
    virtual HRESULT impl_InsertItem (
        int index,
        IAvnMenuItem* item
    ) = 0;
    HRESULT InsertItem (
        int index,
        const ComPtr<IAvnMenuItem>& item
    );
    virtual HRESULT impl_RemoveItem (
        IAvnMenuItem* item
    ) = 0;
    HRESULT RemoveItem (
        const ComPtr<IAvnMenuItem>& item
    );
    virtual HRESULT impl_SetTitle (
        char* utf8String
    ) = 0;
    HRESULT SetTitle (
        char* utf8String
    );
    virtual HRESULT impl_Clear () = 0;
    HRESULT Clear ();
};
COMINTERFACE(IAvnPredicateCallback, 59e0586d, bd1c, 4b85, 98, 82, 80, d4, 48, b0, fe, d9) : IUnknown
{
    virtual bool impl_Evaluate () = 0;
    bool Evaluate ();
};
COMINTERFACE(IAvnMenuItem, f890219a, 1720, 4cd5, 9a, 26, cd, 95, fc, cb, f5, 3c) : IUnknown
{
    virtual HRESULT impl_SetSubMenu (
        IAvnMenu* menu
    ) = 0;
    HRESULT SetSubMenu (
        const ComPtr<IAvnMenu>& menu
    );
    virtual HRESULT impl_SetTitle (
        char* utf8String
    ) = 0;
    HRESULT SetTitle (
        char* utf8String
    );
    virtual HRESULT impl_SetToolTip (
        char* utf8String
    ) = 0;
    HRESULT SetToolTip (
        char* utf8String
    );
    virtual HRESULT impl_SetGesture (
        AvnKey key,
        AvnInputModifiers modifiers
    ) = 0;
    HRESULT SetGesture (
        AvnKey key,
        AvnInputModifiers modifiers
    );
    virtual HRESULT impl_SetAction (
        IAvnPredicateCallback* predicate,
        IAvnActionCallback* callback
    ) = 0;
    HRESULT SetAction (
        const ComPtr<IAvnPredicateCallback>& predicate,
        const ComPtr<IAvnActionCallback>& callback
    );
    virtual HRESULT impl_SetIsChecked (
        bool isChecked
    ) = 0;
    HRESULT SetIsChecked (
        bool isChecked
    );
    virtual HRESULT impl_SetIsVisible (
        bool isVisible
    ) = 0;
    HRESULT SetIsVisible (
        bool isVisible
    );
    virtual HRESULT impl_SetToggleType (
        AvnMenuItemToggleType toggleType
    ) = 0;
    HRESULT SetToggleType (
        AvnMenuItemToggleType toggleType
    );
    virtual HRESULT impl_SetIcon (
        void* data,
        size_t length
    ) = 0;
    HRESULT SetIcon (
        void* data,
        size_t length
    );
};
COMINTERFACE(IAvnMenuEvents, 0af7df53, 7632, 42f4, a6, 50, 09, 92, c3, 61, b4, 77) : IUnknown
{
    virtual void impl_NeedsUpdate () = 0;
    void NeedsUpdate ();
    virtual void impl_Opening () = 0;
    void Opening ();
    virtual void impl_Closed () = 0;
    void Closed ();
};
COMINTERFACE(IAvnStringArray, 5142bb41, 66ab, 49e7, bb, 37, cd, 07, 9c, 00, 0f, 27) : IUnknown
{
    virtual unsigned int impl_GetCount () = 0;
    unsigned int GetCount ();
    virtual HRESULT impl_Get (
        unsigned int index,
        IAvnString** ppv
    ) = 0;
    HRESULT Get (
        unsigned int index,
        ComPtr<IAvnString>& ppv
    );
};
COMINTERFACE(IAvnDndResultCallback, a13d2382, 3b3a, 4d1c, 9b, 27, 8f, 34, 65, 3d, 3f, 01) : IUnknown
{
    virtual void impl_OnDragAndDropComplete (
        AvnDragDropEffects effecct
    ) = 0;
    void OnDragAndDropComplete (
        AvnDragDropEffects effecct
    );
};
COMINTERFACE(IAvnGCHandleDeallocatorCallback, f07c608e, 52e9, 422d, 83, 6e, c7, 0f, 6e, 9b, 80, f5) : IUnknown
{
    virtual void impl_FreeGCHandle (
        void* handle
    ) = 0;
    void FreeGCHandle (
        void* handle
    );
};
COMINTERFACE(IAvnDispatcher, 96688589, 5dc7, 41ec, 9c, e3, d4, 81, 94, 24, 54, ee) : IUnknown
{
    virtual void impl_Post (
        IAvnActionCallback* cb
    ) = 0;
    void Post (
        const ComPtr<IAvnActionCallback>& cb
    );
};
COMINTERFACE(IAvnNativeControlHost, 91c7f677, f26b, 4ff3, 93, cc, cf, 15, aa, 96, 6f, fa) : IUnknown
{
    virtual HRESULT impl_CreateDefaultChild (
        void* parent,
        void** retOut
    ) = 0;
    HRESULT CreateDefaultChild (
        void* parent,
        void** retOut
    );
    virtual IAvnNativeControlHostTopLevelAttachment* impl_CreateAttachment () = 0;
    ComPtr<IAvnNativeControlHostTopLevelAttachment> CreateAttachment ();
    virtual void impl_DestroyDefaultChild (
        void* child
    ) = 0;
    void DestroyDefaultChild (
        void* child
    );
};
COMINTERFACE(IAvnNativeControlHostTopLevelAttachment, 14a9e164, 1aae, 4271, bb, 78, 7b, 52, 30, 99, 9b, 52) : IUnknown
{
    virtual void* impl_GetParentHandle () = 0;
    void* GetParentHandle ();
    virtual HRESULT impl_InitializeWithChildHandle (
        void* child
    ) = 0;
    HRESULT InitializeWithChildHandle (
        void* child
    );
    virtual HRESULT impl_AttachTo (
        IAvnNativeControlHost* host
    ) = 0;
    HRESULT AttachTo (
        const ComPtr<IAvnNativeControlHost>& host
    );
    virtual void impl_ShowInBounds (
        float x,
        float y,
        float width,
        float height
    ) = 0;
    void ShowInBounds (
        float x,
        float y,
        float width,
        float height
    );
    virtual void impl_HideWithSize (
        float width,
        float height
    ) = 0;
    void HideWithSize (
        float width,
        float height
    );
    virtual void impl_ReleaseChild () = 0;
    void ReleaseChild ();
};
COMINTERFACE(IAvnApplicationEvents, 6575b5af, f27a, 4609, 86, 6c, f1, f0, 14, c2, 0f, 79) : IUnknown
{
    virtual void impl_FilesOpened (
        IAvnStringArray* args
    ) = 0;
    void FilesOpened (
        const ComPtr<IAvnStringArray>& args
    );
    virtual void impl_UrlsOpened (
        IAvnStringArray* urls
    ) = 0;
    void UrlsOpened (
        const ComPtr<IAvnStringArray>& urls
    );
    virtual AvnShutdownReply impl_TryShutdown (
        bool isOSShutdown
    ) = 0;
    AvnShutdownReply TryShutdown (
        bool isOSShutdown
    );
    virtual void impl_OnReopen () = 0;
    void OnReopen ();
    virtual void impl_OnHide () = 0;
    void OnHide ();
    virtual void impl_OnUnhide () = 0;
    void OnUnhide ();
    virtual void impl_OnActivate () = 0;
    void OnActivate ();
    virtual void impl_OnDeactivate () = 0;
    void OnDeactivate ();
    virtual void impl_OnTerminating () = 0;
    void OnTerminating ();
};
COMINTERFACE(IAvnApplicationCommands, b4284791, 055b, 4313, 8c, 2e, 50, f0, a8, c7, 2c, e9) : IUnknown
{
    virtual HRESULT impl_UnhideApp () = 0;
    HRESULT UnhideApp ();
    virtual HRESULT impl_HideApp () = 0;
    HRESULT HideApp ();
    virtual HRESULT impl_ShowAll () = 0;
    HRESULT ShowAll ();
    virtual HRESULT impl_HideOthers () = 0;
    HRESULT HideOthers ();
};
COMINTERFACE(IAvnAutomationPeer, b87016f3, 7eec, 41de, b3, 85, 07, 84, 4c, 26, 8d, c4) : IUnknown
{
    virtual IAvnAutomationNode* impl_GetNode () = 0;
    ComPtr<IAvnAutomationNode> GetNode ();
    virtual void impl_SetNode (
        IAvnAutomationNode* node
    ) = 0;
    void SetNode (
        const ComPtr<IAvnAutomationNode>& node
    );
    virtual IAvnString* impl_GetAcceleratorKey () = 0;
    ComPtr<IAvnString> GetAcceleratorKey ();
    virtual IAvnString* impl_GetAccessKey () = 0;
    ComPtr<IAvnString> GetAccessKey ();
    virtual AvnAutomationControlType impl_GetAutomationControlType () = 0;
    AvnAutomationControlType GetAutomationControlType ();
    virtual IAvnString* impl_GetAutomationId () = 0;
    ComPtr<IAvnString> GetAutomationId ();
    virtual AvnRect impl_GetBoundingRectangle () = 0;
    AvnRect GetBoundingRectangle ();
    virtual IAvnAutomationPeerArray* impl_GetChildren () = 0;
    ComPtr<IAvnAutomationPeerArray> GetChildren ();
    virtual IAvnString* impl_GetClassName () = 0;
    ComPtr<IAvnString> GetClassName ();
    virtual IAvnAutomationPeer* impl_GetLabeledBy () = 0;
    ComPtr<IAvnAutomationPeer> GetLabeledBy ();
    virtual IAvnString* impl_GetName () = 0;
    ComPtr<IAvnString> GetName ();
    virtual IAvnAutomationPeer* impl_GetParent () = 0;
    ComPtr<IAvnAutomationPeer> GetParent ();
    virtual IAvnAutomationPeer* impl_GetTemplatedParent () = 0;
    ComPtr<IAvnAutomationPeer> GetTemplatedParent ();
    virtual IAvnAutomationPeer* impl_GetVisualRoot () = 0;
    ComPtr<IAvnAutomationPeer> GetVisualRoot ();
    virtual bool impl_HasKeyboardFocus () = 0;
    bool HasKeyboardFocus ();
    virtual bool impl_IsContentElement () = 0;
    bool IsContentElement ();
    virtual bool impl_IsControlElement () = 0;
    bool IsControlElement ();
    virtual bool impl_IsEnabled () = 0;
    bool IsEnabled ();
    virtual bool impl_IsKeyboardFocusable () = 0;
    bool IsKeyboardFocusable ();
    virtual void impl_SetFocus () = 0;
    void SetFocus ();
    virtual bool impl_ShowContextMenu () = 0;
    bool ShowContextMenu ();
    virtual bool impl_HasContextMenu () = 0;
    bool HasContextMenu ();
    virtual void impl_BringIntoView () = 0;
    void BringIntoView ();
    virtual IAvnAutomationPeer* impl_GetRootPeer () = 0;
    ComPtr<IAvnAutomationPeer> GetRootPeer ();
    virtual bool impl_IsInteropPeer () = 0;
    bool IsInteropPeer ();
    virtual void* impl_InteropPeer_GetNativeControlHandle () = 0;
    void* InteropPeer_GetNativeControlHandle ();
    virtual bool impl_IsRootProvider () = 0;
    bool IsRootProvider ();
    virtual IAvnWindowBase* impl_RootProvider_GetWindow () = 0;
    ComPtr<IAvnWindowBase> RootProvider_GetWindow ();
    virtual IAvnAutomationPeer* impl_RootProvider_GetFocus () = 0;
    ComPtr<IAvnAutomationPeer> RootProvider_GetFocus ();
    virtual IAvnAutomationPeer* impl_RootProvider_GetPeerFromPoint (
        AvnPoint point
    ) = 0;
    ComPtr<IAvnAutomationPeer> RootProvider_GetPeerFromPoint (
        AvnPoint point
    );
    virtual bool impl_IsEmbeddedRootProvider () = 0;
    bool IsEmbeddedRootProvider ();
    virtual IAvnAutomationPeer* impl_EmbeddedRootProvider_GetFocus () = 0;
    ComPtr<IAvnAutomationPeer> EmbeddedRootProvider_GetFocus ();
    virtual IAvnAutomationPeer* impl_EmbeddedRootProvider_GetPeerFromPoint (
        AvnPoint point
    ) = 0;
    ComPtr<IAvnAutomationPeer> EmbeddedRootProvider_GetPeerFromPoint (
        AvnPoint point
    );
    virtual bool impl_IsExpandCollapseProvider () = 0;
    bool IsExpandCollapseProvider ();
    virtual bool impl_ExpandCollapseProvider_GetIsExpanded () = 0;
    bool ExpandCollapseProvider_GetIsExpanded ();
    virtual bool impl_ExpandCollapseProvider_GetShowsMenu () = 0;
    bool ExpandCollapseProvider_GetShowsMenu ();
    virtual void impl_ExpandCollapseProvider_Expand () = 0;
    void ExpandCollapseProvider_Expand ();
    virtual void impl_ExpandCollapseProvider_Collapse () = 0;
    void ExpandCollapseProvider_Collapse ();
    virtual bool impl_IsInvokeProvider () = 0;
    bool IsInvokeProvider ();
    virtual void impl_InvokeProvider_Invoke () = 0;
    void InvokeProvider_Invoke ();
    virtual bool impl_IsRangeValueProvider () = 0;
    bool IsRangeValueProvider ();
    virtual double impl_RangeValueProvider_GetValue () = 0;
    double RangeValueProvider_GetValue ();
    virtual double impl_RangeValueProvider_GetMinimum () = 0;
    double RangeValueProvider_GetMinimum ();
    virtual double impl_RangeValueProvider_GetMaximum () = 0;
    double RangeValueProvider_GetMaximum ();
    virtual double impl_RangeValueProvider_GetSmallChange () = 0;
    double RangeValueProvider_GetSmallChange ();
    virtual double impl_RangeValueProvider_GetLargeChange () = 0;
    double RangeValueProvider_GetLargeChange ();
    virtual void impl_RangeValueProvider_SetValue (
        double value
    ) = 0;
    void RangeValueProvider_SetValue (
        double value
    );
    virtual bool impl_RangeValueProvider_IsReadOnly () = 0;
    bool RangeValueProvider_IsReadOnly ();
    virtual bool impl_IsSelectionItemProvider () = 0;
    bool IsSelectionItemProvider ();
    virtual bool impl_SelectionItemProvider_IsSelected () = 0;
    bool SelectionItemProvider_IsSelected ();
    virtual void impl_SelectionItemProvider_Select () = 0;
    void SelectionItemProvider_Select ();
    virtual void impl_SelectionItemProvider_AddToSelection () = 0;
    void SelectionItemProvider_AddToSelection ();
    virtual void impl_SelectionItemProvider_RemoveFromSelection () = 0;
    void SelectionItemProvider_RemoveFromSelection ();
    virtual IAvnAutomationPeer* impl_SelectionItemProvider_GetSelectionContainer () = 0;
    ComPtr<IAvnAutomationPeer> SelectionItemProvider_GetSelectionContainer ();
    virtual IAvnAutomationPeer* impl_ScrollProvider_GetHorizontalScrollBar () = 0;
    ComPtr<IAvnAutomationPeer> ScrollProvider_GetHorizontalScrollBar ();
    virtual IAvnAutomationPeer* impl_ScrollProvider_GetVerticalScrollBar () = 0;
    ComPtr<IAvnAutomationPeer> ScrollProvider_GetVerticalScrollBar ();
    virtual bool impl_IsToggleProvider () = 0;
    bool IsToggleProvider ();
    virtual int impl_ToggleProvider_GetToggleState () = 0;
    int ToggleProvider_GetToggleState ();
    virtual void impl_ToggleProvider_Toggle () = 0;
    void ToggleProvider_Toggle ();
    virtual bool impl_IsValueProvider () = 0;
    bool IsValueProvider ();
    virtual IAvnString* impl_ValueProvider_GetValue () = 0;
    ComPtr<IAvnString> ValueProvider_GetValue ();
    virtual void impl_ValueProvider_SetValue (
        const char* value
    ) = 0;
    void ValueProvider_SetValue (
        const char* value
    );
    virtual bool impl_ValueProvider_IsReadOnly () = 0;
    bool ValueProvider_IsReadOnly ();
    virtual IAvnString* impl_GetHelpText () = 0;
    ComPtr<IAvnString> GetHelpText ();
    virtual IAvnString* impl_GetPlaceholderText () = 0;
    ComPtr<IAvnString> GetPlaceholderText ();
    virtual AvnLandmarkType impl_GetLandmarkType () = 0;
    AvnLandmarkType GetLandmarkType ();
    virtual int impl_GetHeadingLevel () = 0;
    int GetHeadingLevel ();
    virtual bool impl_IsPassword () = 0;
    bool IsPassword ();
    virtual AvnLiveSetting impl_GetLiveSetting () = 0;
    AvnLiveSetting GetLiveSetting ();
};
COMINTERFACE(IAvnAutomationPeerArray, b00af5da, 78af, 4b33, bf, ff, 4c, e1, 3a, 62, 39, a9) : IUnknown
{
    virtual unsigned int impl_GetCount () = 0;
    unsigned int GetCount ();
    virtual HRESULT impl_Get (
        unsigned int index,
        IAvnAutomationPeer** ppv
    ) = 0;
    HRESULT Get (
        unsigned int index,
        ComPtr<IAvnAutomationPeer>& ppv
    );
};
COMINTERFACE(IAvnAutomationNode, 004dc40b, e435, 49dc, ba, c5, 62, 72, ee, 35, 38, 2a) : IUnknown
{
    virtual void impl_Dispose () = 0;
    void Dispose ();
    virtual void impl_ChildrenChanged () = 0;
    void ChildrenChanged ();
    virtual void impl_PropertyChanged (
        AvnAutomationProperty property
    ) = 0;
    void PropertyChanged (
        AvnAutomationProperty property
    );
    virtual void impl_FocusChanged () = 0;
    void FocusChanged ();
};
COMINTERFACE(IAvnPlatformSettings, d1f009cc, 9d2d, 493b, 84, 5d, 90, d2, c1, 04, ba, ae) : IUnknown
{
    virtual AvnPlatformThemeVariant impl_GetPlatformTheme () = 0;
    AvnPlatformThemeVariant GetPlatformTheme ();
    virtual unsigned int impl_GetAccentColor () = 0;
    unsigned int GetAccentColor ();
    virtual void impl_RegisterColorsChange (
        IAvnActionCallback* callback
    ) = 0;
    void RegisterColorsChange (
        const ComPtr<IAvnActionCallback>& callback
    );
    virtual HRESULT impl_GetPreferredLanguage (
        IAvnString** ret
    ) = 0;
    HRESULT GetPreferredLanguage (
        ComPtr<IAvnString>& ret
    );
    virtual void impl_RegisterLanguageChange (
        IAvnActionCallback* callback
    ) = 0;
    void RegisterLanguageChange (
        const ComPtr<IAvnActionCallback>& callback
    );
};
COMINTERFACE(IAvnPlatformBehaviorInhibition, 12edf00d, 5803, 4d3f, 99, 47, b4, 84, 0e, 5e, 93, 72) : IUnknown
{
    virtual void impl_SetInhibitAppSleep (
        bool inhibitAppSleep,
        char* reason
    ) = 0;
    void SetInhibitAppSleep (
        bool inhibitAppSleep,
        char* reason
    );
};
COMINTERFACE(IAvnPlatformRenderTimer, 22edf20d, 5803, 2d3f, 92, 47, b4, 84, 2e, 5e, 93, 22) : IUnknown
{
    virtual int impl_RegisterTick (
        IAvnActionCallback* callback
    ) = 0;
    int RegisterTick (
        const ComPtr<IAvnActionCallback>& callback
    );
    virtual void impl_Start () = 0;
    void Start ();
    virtual void impl_Stop () = 0;
    void Stop ();
    virtual bool impl_RunsInBackground () = 0;
    bool RunsInBackground ();
};
inline HRESULT IAvaloniaNativeFactory::Initialize (
    const ComPtr<IAvnGCHandleDeallocatorCallback>& deallocator,
    const ComPtr<IAvnApplicationEvents>& appCb,
    const ComPtr<IAvnDispatcher>& dispatcher
)
{
    return impl_Initialize(deallocator._microcom_get(), appCb._microcom_get(), dispatcher._microcom_get());
}
inline ComPtr<IAvnMacOptions> IAvaloniaNativeFactory::GetMacOptions ()
{
    ComPtr<IAvnMacOptions> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetMacOptions(), true);
    return __microcom_rv;
}
inline HRESULT IAvaloniaNativeFactory::CreateTopLevel (
    const ComPtr<IAvnTopLevelEvents>& cb,
    ComPtr<IAvnTopLevel>& ppv
)
{
    return impl_CreateTopLevel(cb._microcom_get(), ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateWindow (
    const ComPtr<IAvnWindowEvents>& cb,
    ComPtr<IAvnWindow>& ppv
)
{
    return impl_CreateWindow(cb._microcom_get(), ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreatePopup (
    const ComPtr<IAvnWindowEvents>& cb,
    ComPtr<IAvnPopup>& ppv
)
{
    return impl_CreatePopup(cb._microcom_get(), ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreatePlatformThreadingInterface (
    ComPtr<IAvnPlatformThreadingInterface>& ppv
)
{
    return impl_CreatePlatformThreadingInterface(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateStorageProvider (
    ComPtr<IAvnStorageProvider>& ppv
)
{
    return impl_CreateStorageProvider(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateScreens (
    const ComPtr<IAvnScreenEvents>& cb,
    ComPtr<IAvnScreens>& ppv
)
{
    return impl_CreateScreens(cb._microcom_get(), ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateClipboard (
    ComPtr<IAvnClipboard>& ppv
)
{
    return impl_CreateClipboard(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateCursorFactory (
    ComPtr<IAvnCursorFactory>& ppv
)
{
    return impl_CreateCursorFactory(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::ObtainGlDisplay (
    ComPtr<IAvnGlDisplay>& ppv
)
{
    return impl_ObtainGlDisplay(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::ObtainMetalDisplay (
    ComPtr<IAvnMetalDisplay>& ppv
)
{
    return impl_ObtainMetalDisplay(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::SetAppMenu (
    const ComPtr<IAvnMenu>& menu
)
{
    return impl_SetAppMenu(menu._microcom_get());
}
inline HRESULT IAvaloniaNativeFactory::SetServicesMenu (
    const ComPtr<IAvnMenu>& menu
)
{
    return impl_SetServicesMenu(menu._microcom_get());
}
inline HRESULT IAvaloniaNativeFactory::CreateMenu (
    const ComPtr<IAvnMenuEvents>& cb,
    ComPtr<IAvnMenu>& ppv
)
{
    return impl_CreateMenu(cb._microcom_get(), ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateMenuItem (
    ComPtr<IAvnMenuItem>& ppv
)
{
    return impl_CreateMenuItem(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateMenuItemSeparator (
    ComPtr<IAvnMenuItem>& ppv
)
{
    return impl_CreateMenuItemSeparator(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateTrayIcon (
    ComPtr<IAvnTrayIcon>& ppv
)
{
    return impl_CreateTrayIcon(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateApplicationCommands (
    ComPtr<IAvnApplicationCommands>& ppv
)
{
    return impl_CreateApplicationCommands(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreatePlatformSettings (
    ComPtr<IAvnPlatformSettings>& ppv
)
{
    return impl_CreatePlatformSettings(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreatePlatformBehaviorInhibition (
    ComPtr<IAvnPlatformBehaviorInhibition>& ppv
)
{
    return impl_CreatePlatformBehaviorInhibition(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreatePlatformRenderTimer (
    ComPtr<IAvnPlatformRenderTimer>& ppv
)
{
    return impl_CreatePlatformRenderTimer(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::ImportMTLSharedEvent (
    void* idMtlSharedEvent,
    ComPtr<IAvnMTLSharedEvent>& ppv
)
{
    return impl_ImportMTLSharedEvent(idMtlSharedEvent, ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::CreateMemoryManagementHelper (
    ComPtr<IAvnNativeObjectsMemoryManagement>& ppv
)
{
    return impl_CreateMemoryManagementHelper(ppv._microcom_out());
}
inline HRESULT IAvaloniaNativeFactory::SetDockMenu (
    const ComPtr<IAvnMenu>& menu
)
{
    return impl_SetDockMenu(menu._microcom_get());
}
inline HRESULT IAvnString::Pointer (
    void** retOut
)
{
    return impl_Pointer(retOut);
}
inline HRESULT IAvnString::Length (
    int* ret
)
{
    return impl_Length(ret);
}
inline HRESULT IAvnTopLevel::GetClientSize (
    AvnSize* ret
)
{
    return impl_GetClientSize(ret);
}
inline HRESULT IAvnTopLevel::GetScaling (
    double* ret
)
{
    return impl_GetScaling(ret);
}
inline HRESULT IAvnTopLevel::Invalidate ()
{
    return impl_Invalidate();
}
inline HRESULT IAvnTopLevel::PointToClient (
    AvnPoint point,
    AvnPoint* ret
)
{
    return impl_PointToClient(point, ret);
}
inline HRESULT IAvnTopLevel::PointToScreen (
    AvnPoint point,
    AvnPoint* ret
)
{
    return impl_PointToScreen(point, ret);
}
inline HRESULT IAvnTopLevel::SetCursor (
    const ComPtr<IAvnCursor>& cursor
)
{
    return impl_SetCursor(cursor._microcom_get());
}
inline HRESULT IAvnTopLevel::CreateGlRenderTarget (
    const ComPtr<IAvnGlContext>& context,
    ComPtr<IAvnGlSurfaceRenderTarget>& ret
)
{
    return impl_CreateGlRenderTarget(context._microcom_get(), ret._microcom_out());
}
inline HRESULT IAvnTopLevel::CreateSoftwareRenderTarget (
    ComPtr<IAvnSoftwareRenderTarget>& ret
)
{
    return impl_CreateSoftwareRenderTarget(ret._microcom_out());
}
inline HRESULT IAvnTopLevel::CreateMetalRenderTarget (
    const ComPtr<IAvnMetalDevice>& device,
    ComPtr<IAvnMetalRenderTarget>& ret
)
{
    return impl_CreateMetalRenderTarget(device._microcom_get(), ret._microcom_out());
}
inline HRESULT IAvnTopLevel::ObtainNSViewHandle (
    void** retOut
)
{
    return impl_ObtainNSViewHandle(retOut);
}
inline HRESULT IAvnTopLevel::ObtainNSViewHandleRetained (
    void** retOut
)
{
    return impl_ObtainNSViewHandleRetained(retOut);
}
inline HRESULT IAvnTopLevel::CreateNativeControlHost (
    ComPtr<IAvnNativeControlHost>& retOut
)
{
    return impl_CreateNativeControlHost(retOut._microcom_out());
}
inline HRESULT IAvnTopLevel::GetInputMethod (
    ComPtr<IAvnTextInputMethod>& ppv
)
{
    return impl_GetInputMethod(ppv._microcom_out());
}
inline HRESULT IAvnTopLevel::SetTransparencyMode (
    AvnWindowTransparencyMode mode
)
{
    return impl_SetTransparencyMode(mode);
}
inline HRESULT IAvnTopLevel::GetCurrentDisplayId (
    unsigned int* ret
)
{
    return impl_GetCurrentDisplayId(ret);
}
inline HRESULT IAvnTopLevel::BeginDragAndDropOperation (
    AvnDragDropEffects effects,
    AvnPoint point,
    const ComPtr<IAvnClipboardDataSource>& source,
    const ComPtr<IAvnDndResultCallback>& callback,
    void* sourceHandle
)
{
    return impl_BeginDragAndDropOperation(effects, point, source._microcom_get(), callback._microcom_get(), sourceHandle);
}
inline HRESULT IAvnWindowBase::GetFrameSize (
    AvnSize* result
)
{
    return impl_GetFrameSize(result);
}
inline HRESULT IAvnWindowBase::SetFrameThemeVariant (
    AvnPlatformThemeVariant mode
)
{
    return impl_SetFrameThemeVariant(mode);
}
inline HRESULT IAvnWindowBase::SetParent (
    const ComPtr<IAvnWindowBase>& parent
)
{
    return impl_SetParent(parent._microcom_get());
}
inline HRESULT IAvnWindowBase::Show (
    bool activate,
    bool isDialog
)
{
    return impl_Show(activate, isDialog);
}
inline HRESULT IAvnWindowBase::Hide ()
{
    return impl_Hide();
}
inline HRESULT IAvnWindowBase::Close ()
{
    return impl_Close();
}
inline HRESULT IAvnWindowBase::Activate ()
{
    return impl_Activate();
}
inline HRESULT IAvnWindowBase::SetMinMaxSize (
    AvnSize minSize,
    AvnSize maxSize
)
{
    return impl_SetMinMaxSize(minSize, maxSize);
}
inline HRESULT IAvnWindowBase::Resize (
    double width,
    double height,
    AvnPlatformResizeReason reason
)
{
    return impl_Resize(width, height, reason);
}
inline HRESULT IAvnWindowBase::BeginMoveDrag ()
{
    return impl_BeginMoveDrag();
}
inline HRESULT IAvnWindowBase::BeginResizeDrag (
    AvnWindowEdge edge
)
{
    return impl_BeginResizeDrag(edge);
}
inline HRESULT IAvnWindowBase::GetPosition (
    AvnPoint* ret
)
{
    return impl_GetPosition(ret);
}
inline HRESULT IAvnWindowBase::SetPosition (
    AvnPoint point
)
{
    return impl_SetPosition(point);
}
inline HRESULT IAvnWindowBase::SetTopMost (
    bool value
)
{
    return impl_SetTopMost(value);
}
inline HRESULT IAvnWindowBase::SetMainMenu (
    const ComPtr<IAvnMenu>& menu
)
{
    return impl_SetMainMenu(menu._microcom_get());
}
inline HRESULT IAvnWindowBase::ObtainNSWindowHandle (
    void** retOut
)
{
    return impl_ObtainNSWindowHandle(retOut);
}
inline HRESULT IAvnWindowBase::ObtainNSWindowHandleRetained (
    void** retOut
)
{
    return impl_ObtainNSWindowHandleRetained(retOut);
}
inline HRESULT IAvnPopup::SetHitTestVisible (
    bool value
)
{
    return impl_SetHitTestVisible(value);
}
inline HRESULT IAvnWindow::SetEnabled (
    bool enable
)
{
    return impl_SetEnabled(enable);
}
inline HRESULT IAvnWindow::SetCanResize (
    bool value
)
{
    return impl_SetCanResize(value);
}
inline HRESULT IAvnWindow::SetCanMinimize (
    bool value
)
{
    return impl_SetCanMinimize(value);
}
inline HRESULT IAvnWindow::SetCanMaximize (
    bool value
)
{
    return impl_SetCanMaximize(value);
}
inline HRESULT IAvnWindow::SetDecorations (
    SystemDecorations value
)
{
    return impl_SetDecorations(value);
}
inline HRESULT IAvnWindow::SetTitle (
    char* utf8Title
)
{
    return impl_SetTitle(utf8Title);
}
inline HRESULT IAvnWindow::SetTitleBarColor (
    AvnColor color
)
{
    return impl_SetTitleBarColor(color);
}
inline HRESULT IAvnWindow::SetWindowState (
    AvnWindowState state
)
{
    return impl_SetWindowState(state);
}
inline HRESULT IAvnWindow::GetWindowState (
    AvnWindowState* ret
)
{
    return impl_GetWindowState(ret);
}
inline HRESULT IAvnWindow::TakeFocusFromChildren ()
{
    return impl_TakeFocusFromChildren();
}
inline HRESULT IAvnWindow::SetExtendClientArea (
    bool enable
)
{
    return impl_SetExtendClientArea(enable);
}
inline HRESULT IAvnWindow::GetExtendTitleBarHeight (
    double* ret
)
{
    return impl_GetExtendTitleBarHeight(ret);
}
inline HRESULT IAvnWindow::SetExtendTitleBarHeight (
    double value
)
{
    return impl_SetExtendTitleBarHeight(value);
}
inline HRESULT IAvnWindow::GetWindowZOrder (
    long* ret
)
{
    return impl_GetWindowZOrder(ret);
}
inline void IAvnTopLevelEvents::Closed ()
{
    impl_Closed();
}
inline HRESULT IAvnTopLevelEvents::Paint ()
{
    return impl_Paint();
}
inline void IAvnTopLevelEvents::Resized (
    const AvnSize& size,
    AvnPlatformResizeReason reason
)
{
    impl_Resized(size, reason);
}
inline void IAvnTopLevelEvents::RawMouseEvent (
    AvnRawMouseEventType type,
    AvnPointerDeviceType deviceType,
    u_int64_t timeStamp,
    AvnInputModifiers modifiers,
    AvnPoint point,
    AvnVector delta,
    float pressure,
    int pressureStage,
    float xTilt,
    float yTilt,
    AvnGesturePhase phase,
    AvnGesturePhase momentumPhase,
    AvnVector rawDelta,
    bool hasPreciseScrollingDeltas
)
{
    impl_RawMouseEvent(type, deviceType, timeStamp, modifiers, point, delta, pressure, pressureStage, xTilt, yTilt, phase, momentumPhase, rawDelta, hasPreciseScrollingDeltas);
}
inline bool IAvnTopLevelEvents::RawKeyEvent (
    AvnRawKeyEventType type,
    u_int64_t timeStamp,
    AvnInputModifiers modifiers,
    AvnKey key,
    AvnPhysicalKey physicalKey,
    const char* keySymbol,
    const ComPtr<IAvnString>& keyText,
    const ComPtr<IAvnString>& alternateKeyText,
    AvnKeyEventInfo info
)
{
    return impl_RawKeyEvent(type, timeStamp, modifiers, key, physicalKey, keySymbol, keyText._microcom_get(), alternateKeyText._microcom_get(), info);
}
inline bool IAvnTopLevelEvents::RawTextInputEvent (
    u_int64_t timeStamp,
    const char* text
)
{
    return impl_RawTextInputEvent(timeStamp, text);
}
inline void IAvnTopLevelEvents::ScalingChanged (
    double scaling
)
{
    impl_ScalingChanged(scaling);
}
inline void IAvnTopLevelEvents::LostFocus ()
{
    impl_LostFocus();
}
inline ComPtr<IAvnAutomationPeer> IAvnTopLevelEvents::GetAutomationPeer ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetAutomationPeer(), true);
    return __microcom_rv;
}
inline AvnDragDropEffects IAvnTopLevelEvents::DragEvent (
    AvnDragEventType type,
    AvnPoint position,
    AvnInputModifiers modifiers,
    AvnDragDropEffects effects,
    const ComPtr<IAvnClipboard>& clipboard,
    void* dataTransferHandle
)
{
    return impl_DragEvent(type, position, modifiers, effects, clipboard._microcom_get(), dataTransferHandle);
}
inline void IAvnWindowBaseEvents::Activated ()
{
    impl_Activated();
}
inline void IAvnWindowBaseEvents::Deactivated ()
{
    impl_Deactivated();
}
inline void IAvnWindowBaseEvents::PositionChanged (
    AvnPoint position
)
{
    impl_PositionChanged(position);
}
inline bool IAvnWindowEvents::Closing ()
{
    return impl_Closing();
}
inline void IAvnWindowEvents::WindowStateChanged (
    AvnWindowState state
)
{
    impl_WindowStateChanged(state);
}
inline void IAvnWindowEvents::GotInputWhenDisabled ()
{
    impl_GotInputWhenDisabled();
}
inline void IAvnTextInputMethodClient::SetPreeditText (
    char* preeditText
)
{
    impl_SetPreeditText(preeditText);
}
inline void IAvnTextInputMethodClient::SelectInSurroundingText (
    int start,
    int end
)
{
    impl_SelectInSurroundingText(start, end);
}
inline HRESULT IAvnTextInputMethod::SetClient (
    const ComPtr<IAvnTextInputMethodClient>& client
)
{
    return impl_SetClient(client._microcom_get());
}
inline void IAvnTextInputMethod::Reset ()
{
    impl_Reset();
}
inline void IAvnTextInputMethod::SetCursorRect (
    AvnRect rect
)
{
    impl_SetCursorRect(rect);
}
inline void IAvnTextInputMethod::SetSurroundingText (
    char* text,
    int start,
    int end
)
{
    impl_SetSurroundingText(text, start, end);
}
inline void IAvnTextInputMethod::SetSelectionInSurroundingText (
    int start,
    int end
)
{
    impl_SetSelectionInSurroundingText(start, end);
}
inline HRESULT IAvnMacOptions::SetShowInDock (
    int show
)
{
    return impl_SetShowInDock(show);
}
inline HRESULT IAvnMacOptions::SetApplicationTitle (
    char* utf8string
)
{
    return impl_SetApplicationTitle(utf8string);
}
inline HRESULT IAvnMacOptions::SetDisableSetProcessName (
    int disable
)
{
    return impl_SetDisableSetProcessName(disable);
}
inline HRESULT IAvnMacOptions::SetDisableAppDelegate (
    int disable
)
{
    return impl_SetDisableAppDelegate(disable);
}
inline void IAvnActionCallback::Run ()
{
    impl_Run();
}
inline void IAvnPlatformThreadingInterfaceEvents::Signaled ()
{
    impl_Signaled();
}
inline void IAvnPlatformThreadingInterfaceEvents::Timer ()
{
    impl_Timer();
}
inline void IAvnPlatformThreadingInterfaceEvents::ReadyForBackgroundProcessing ()
{
    impl_ReadyForBackgroundProcessing();
}
inline void IAvnLoopCancellation::Cancel ()
{
    impl_Cancel();
}
inline bool IAvnPlatformThreadingInterface::GetCurrentThreadIsLoopThread ()
{
    return impl_GetCurrentThreadIsLoopThread();
}
inline void IAvnPlatformThreadingInterface::SetEvents (
    const ComPtr<IAvnPlatformThreadingInterfaceEvents>& cb
)
{
    impl_SetEvents(cb._microcom_get());
}
inline ComPtr<IAvnLoopCancellation> IAvnPlatformThreadingInterface::CreateLoopCancellation ()
{
    ComPtr<IAvnLoopCancellation> __microcom_rv;
    __microcom_rv._microcom_attach(impl_CreateLoopCancellation(), true);
    return __microcom_rv;
}
inline void IAvnPlatformThreadingInterface::RunLoop (
    const ComPtr<IAvnLoopCancellation>& cancel
)
{
    impl_RunLoop(cancel._microcom_get());
}
inline void IAvnPlatformThreadingInterface::Signal ()
{
    impl_Signal();
}
inline void IAvnPlatformThreadingInterface::UpdateTimer (
    int ms
)
{
    impl_UpdateTimer(ms);
}
inline void IAvnPlatformThreadingInterface::RequestBackgroundProcessing ()
{
    impl_RequestBackgroundProcessing();
}
inline void IAvnSystemDialogEvents::OnCompleted (
    const ComPtr<IAvnStringArray>& array
)
{
    impl_OnCompleted(array._microcom_get());
}
inline void IAvnSystemDialogEvents::OnCompletedWithFilter (
    const ComPtr<IAvnStringArray>& array,
    int selectedFilterIndex
)
{
    impl_OnCompletedWithFilter(array._microcom_get(), selectedFilterIndex);
}
inline void IAvnStorageProvider::SelectFolderDialog (
    const ComPtr<IAvnTopLevel>& parentTopLevel,
    const ComPtr<IAvnSystemDialogEvents>& events,
    bool allowMultiple,
    const char* title,
    const char* initialPath
)
{
    impl_SelectFolderDialog(parentTopLevel._microcom_get(), events._microcom_get(), allowMultiple, title, initialPath);
}
inline void IAvnStorageProvider::OpenFileDialog (
    const ComPtr<IAvnTopLevel>& parentTopLevel,
    const ComPtr<IAvnSystemDialogEvents>& events,
    bool allowMultiple,
    const char* title,
    const char* initialDirectory,
    const char* initialFile,
    const ComPtr<IAvnFilePickerFileTypes>& filters
)
{
    impl_OpenFileDialog(parentTopLevel._microcom_get(), events._microcom_get(), allowMultiple, title, initialDirectory, initialFile, filters._microcom_get());
}
inline void IAvnStorageProvider::SaveFileDialog (
    const ComPtr<IAvnTopLevel>& parentTopLevel,
    const ComPtr<IAvnSystemDialogEvents>& events,
    const char* title,
    const char* initialDirectory,
    const char* initialFile,
    const ComPtr<IAvnFilePickerFileTypes>& filters
)
{
    impl_SaveFileDialog(parentTopLevel._microcom_get(), events._microcom_get(), title, initialDirectory, initialFile, filters._microcom_get());
}
inline HRESULT IAvnStorageProvider::SaveBookmarkToBytes (
    const ComPtr<IAvnString>& fileUri,
    void** err,
    ComPtr<IAvnString>& ppv
)
{
    return impl_SaveBookmarkToBytes(fileUri._microcom_get(), err, ppv._microcom_out());
}
inline HRESULT IAvnStorageProvider::ReadBookmarkFromBytes (
    void* ptr,
    int len,
    ComPtr<IAvnString>& ppv
)
{
    return impl_ReadBookmarkFromBytes(ptr, len, ppv._microcom_out());
}
inline void IAvnStorageProvider::ReleaseBookmark (
    const ComPtr<IAvnString>& fileUri
)
{
    impl_ReleaseBookmark(fileUri._microcom_get());
}
inline bool IAvnStorageProvider::OpenSecurityScope (
    const ComPtr<IAvnString>& fileUri
)
{
    return impl_OpenSecurityScope(fileUri._microcom_get());
}
inline void IAvnStorageProvider::CloseSecurityScope (
    const ComPtr<IAvnString>& fileUri
)
{
    impl_CloseSecurityScope(fileUri._microcom_get());
}
inline HRESULT IAvnStorageProvider::TryResolveFileReferenceUri (
    const ComPtr<IAvnString>& fileUri,
    ComPtr<IAvnString>& ret
)
{
    return impl_TryResolveFileReferenceUri(fileUri._microcom_get(), ret._microcom_out());
}
inline int IAvnFilePickerFileTypes::GetCount ()
{
    return impl_GetCount();
}
inline bool IAvnFilePickerFileTypes::IsDefaultType (
    int index
)
{
    return impl_IsDefaultType(index);
}
inline bool IAvnFilePickerFileTypes::IsAnyType (
    int index
)
{
    return impl_IsAnyType(index);
}
inline ComPtr<IAvnString> IAvnFilePickerFileTypes::GetName (
    int index
)
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetName(index), true);
    return __microcom_rv;
}
inline HRESULT IAvnFilePickerFileTypes::GetPatterns (
    int index,
    ComPtr<IAvnStringArray>& ppv
)
{
    return impl_GetPatterns(index, ppv._microcom_out());
}
inline HRESULT IAvnFilePickerFileTypes::GetExtensions (
    int index,
    ComPtr<IAvnStringArray>& ppv
)
{
    return impl_GetExtensions(index, ppv._microcom_out());
}
inline HRESULT IAvnFilePickerFileTypes::GetMimeTypes (
    int index,
    ComPtr<IAvnStringArray>& ppv
)
{
    return impl_GetMimeTypes(index, ppv._microcom_out());
}
inline HRESULT IAvnFilePickerFileTypes::GetAppleUniformTypeIdentifiers (
    int index,
    ComPtr<IAvnStringArray>& ppv
)
{
    return impl_GetAppleUniformTypeIdentifiers(index, ppv._microcom_out());
}
inline HRESULT IAvnScreenEvents::OnChanged ()
{
    return impl_OnChanged();
}
inline HRESULT IAvnScreens::GetScreenIds (
    unsigned int* ptrFirstResult,
    int* ret
)
{
    return impl_GetScreenIds(ptrFirstResult, ret);
}
inline HRESULT IAvnScreens::GetScreen (
    unsigned int screenId,
    void** localizedName,
    AvnScreen* ret
)
{
    return impl_GetScreen(screenId, localizedName, ret);
}
inline HRESULT IAvnClipboard::GetFormats (
    int64_t changeCount,
    ComPtr<IAvnStringArray>& ret
)
{
    return impl_GetFormats(changeCount, ret._microcom_out());
}
inline HRESULT IAvnClipboard::GetItemCount (
    int64_t changeCount,
    int* ret
)
{
    return impl_GetItemCount(changeCount, ret);
}
inline HRESULT IAvnClipboard::GetItemFormats (
    int index,
    int64_t changeCount,
    ComPtr<IAvnStringArray>& ret
)
{
    return impl_GetItemFormats(index, changeCount, ret._microcom_out());
}
inline HRESULT IAvnClipboard::GetItemValueAsString (
    int index,
    int64_t changeCount,
    const char* format,
    ComPtr<IAvnString>& ret
)
{
    return impl_GetItemValueAsString(index, changeCount, format, ret._microcom_out());
}
inline HRESULT IAvnClipboard::GetItemValueAsBytes (
    int index,
    int64_t changeCount,
    const char* format,
    ComPtr<IAvnString>& ret
)
{
    return impl_GetItemValueAsBytes(index, changeCount, format, ret._microcom_out());
}
inline HRESULT IAvnClipboard::Clear (
    int64_t* ret
)
{
    return impl_Clear(ret);
}
inline HRESULT IAvnClipboard::GetChangeCount (
    int64_t* ret
)
{
    return impl_GetChangeCount(ret);
}
inline HRESULT IAvnClipboard::SetData (
    const ComPtr<IAvnClipboardDataSource>& dataSource
)
{
    return impl_SetData(dataSource._microcom_get());
}
inline bool IAvnClipboard::IsTextFormat (
    const char* format
)
{
    return impl_IsTextFormat(format);
}
inline int IAvnClipboardDataSource::GetItemCount ()
{
    return impl_GetItemCount();
}
inline HRESULT IAvnClipboardDataSource::GetItem (
    int index,
    ComPtr<IAvnClipboardDataItem>& ppv
)
{
    return impl_GetItem(index, ppv._microcom_out());
}
inline HRESULT IAvnClipboardDataItem::ProvideFormats (
    ComPtr<IAvnStringArray>& ppv
)
{
    return impl_ProvideFormats(ppv._microcom_out());
}
inline HRESULT IAvnClipboardDataItem::GetValue (
    const char* format,
    ComPtr<IAvnClipboardDataValue>& ppv
)
{
    return impl_GetValue(format, ppv._microcom_out());
}
inline bool IAvnClipboardDataValue::IsString ()
{
    return impl_IsString();
}
inline ComPtr<IAvnString> IAvnClipboardDataValue::AsString ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_AsString(), true);
    return __microcom_rv;
}
inline long IAvnClipboardDataValue::GetByteLength ()
{
    return impl_GetByteLength();
}
inline void IAvnClipboardDataValue::CopyBytesTo (
    void* buffer
)
{
    impl_CopyBytesTo(buffer);
}
inline HRESULT IAvnCursorFactory::GetCursor (
    AvnStandardCursorType cursorType,
    ComPtr<IAvnCursor>& retOut
)
{
    return impl_GetCursor(cursorType, retOut._microcom_out());
}
inline HRESULT IAvnCursorFactory::CreateCustomCursor (
    void* bitmapData,
    size_t length,
    AvnPixelSize hotPixel,
    ComPtr<IAvnCursor>& retOut
)
{
    return impl_CreateCustomCursor(bitmapData, length, hotPixel, retOut._microcom_out());
}
inline HRESULT IAvnSoftwareRenderTarget::SetFrame (
    AvnFramebuffer* fb
)
{
    return impl_SetFrame(fb);
}
inline HRESULT IAvnGlDisplay::CreateContext (
    const ComPtr<IAvnGlContext>& share,
    ComPtr<IAvnGlContext>& ppv
)
{
    return impl_CreateContext(share._microcom_get(), ppv._microcom_out());
}
inline void IAvnGlDisplay::LegacyClearCurrentContext ()
{
    impl_LegacyClearCurrentContext();
}
inline HRESULT IAvnGlDisplay::WrapContext (
    void* native,
    ComPtr<IAvnGlContext>& ppv
)
{
    return impl_WrapContext(native, ppv._microcom_out());
}
inline void* IAvnGlDisplay::GetProcAddress (
    char* proc
)
{
    return impl_GetProcAddress(proc);
}
inline HRESULT IAvnGlContext::MakeCurrent (
    ComPtr<IUnknown>& ppv
)
{
    return impl_MakeCurrent(ppv._microcom_out());
}
inline HRESULT IAvnGlContext::LegacyMakeCurrent ()
{
    return impl_LegacyMakeCurrent();
}
inline int IAvnGlContext::GetSampleCount ()
{
    return impl_GetSampleCount();
}
inline int IAvnGlContext::GetStencilSize ()
{
    return impl_GetStencilSize();
}
inline void* IAvnGlContext::GetNativeHandle ()
{
    return impl_GetNativeHandle();
}
inline int IAvnGlContext::texImageIOSurface2D (
    int target,
    int internal_format,
    int width,
    int height,
    int format,
    int type,
    void* ioSurface,
    int plane
)
{
    return impl_texImageIOSurface2D(target, internal_format, width, height, format, type, ioSurface, plane);
}
inline bool IAvnGlContext::GetIOKitRegistryId (
    uint64_t* value
)
{
    return impl_GetIOKitRegistryId(value);
}
inline HRESULT IAvnGlSurfaceRenderTarget::BeginDrawing (
    ComPtr<IAvnGlSurfaceRenderingSession>& ret
)
{
    return impl_BeginDrawing(ret._microcom_out());
}
inline HRESULT IAvnGlSurfaceRenderingSession::GetPixelSize (
    AvnPixelSize* ret
)
{
    return impl_GetPixelSize(ret);
}
inline HRESULT IAvnGlSurfaceRenderingSession::GetScaling (
    double* ret
)
{
    return impl_GetScaling(ret);
}
inline HRESULT IAvnMetalDisplay::CreateDevice (
    ComPtr<IAvnMetalDevice>& ret
)
{
    return impl_CreateDevice(ret._microcom_out());
}
inline void* IAvnMetalDevice::GetDevice ()
{
    return impl_GetDevice();
}
inline void* IAvnMetalDevice::GetQueue ()
{
    return impl_GetQueue();
}
inline bool IAvnMetalDevice::GetIOKitRegistryId (
    uint64_t* value
)
{
    return impl_GetIOKitRegistryId(value);
}
inline HRESULT IAvnMetalDevice::ImportIOSurface (
    void* handle,
    AvnPixelFormat pixelFormat,
    ComPtr<IAvnMetalTexture>& ppv
)
{
    return impl_ImportIOSurface(handle, pixelFormat, ppv._microcom_out());
}
inline HRESULT IAvnMetalDevice::ImportSharedEvent (
    void* mtlSharedEventInstance,
    ComPtr<IAvnMTLSharedEvent>& ppv
)
{
    return impl_ImportSharedEvent(mtlSharedEventInstance, ppv._microcom_out());
}
inline HRESULT IAvnMetalDevice::SubmitWait (
    const ComPtr<IAvnMTLSharedEvent>& ev,
    uint64_t value
)
{
    return impl_SubmitWait(ev._microcom_get(), value);
}
inline HRESULT IAvnMetalDevice::SubmitSignal (
    const ComPtr<IAvnMTLSharedEvent>& ev,
    uint64_t value
)
{
    return impl_SubmitSignal(ev._microcom_get(), value);
}
inline HRESULT IAvnMetalRenderTarget::BeginDrawing (
    AvnPixelSize size,
    double scaling,
    ComPtr<IAvnMetalRenderingSession>& ret
)
{
    return impl_BeginDrawing(size, scaling, ret._microcom_out());
}
inline bool IAvnMetalRenderTarget::IsReady ()
{
    return impl_IsReady();
}
inline void* IAvnMTLSharedEvent::GetNativeHandle ()
{
    return impl_GetNativeHandle();
}
inline bool IAvnMTLSharedEvent::Wait (
    uint64_t value,
    uint64_t timeoutMS
)
{
    return impl_Wait(value, timeoutMS);
}
inline void IAvnMTLSharedEvent::SetSignaledValue (
    uint64_t value
)
{
    impl_SetSignaledValue(value);
}
inline uint64_t IAvnMTLSharedEvent::GetSignaledValue ()
{
    return impl_GetSignaledValue();
}
inline void* IAvnMetalTexture::GetNativeHandle ()
{
    return impl_GetNativeHandle();
}
inline int IAvnMetalTexture::GetWidth ()
{
    return impl_GetWidth();
}
inline int IAvnMetalTexture::GetHeight ()
{
    return impl_GetHeight();
}
inline int IAvnMetalTexture::GetSampleCount ()
{
    return impl_GetSampleCount();
}
inline void IAvnNativeObjectsMemoryManagement::RetainNSObject (
    void* obj
)
{
    impl_RetainNSObject(obj);
}
inline void IAvnNativeObjectsMemoryManagement::ReleaseNSObject (
    void* obj
)
{
    impl_ReleaseNSObject(obj);
}
inline uint64_t IAvnNativeObjectsMemoryManagement::GetRetainCountForNSObject (
    void* obj
)
{
    return impl_GetRetainCountForNSObject(obj);
}
inline void IAvnNativeObjectsMemoryManagement::RetainCFObject (
    void* obj
)
{
    impl_RetainCFObject(obj);
}
inline void IAvnNativeObjectsMemoryManagement::ReleaseCFObject (
    void* obj
)
{
    impl_ReleaseCFObject(obj);
}
inline int64_t IAvnNativeObjectsMemoryManagement::GetRetainCountForCFObject (
    void* obj
)
{
    return impl_GetRetainCountForCFObject(obj);
}
inline HRESULT IAvnMetalRenderingSession::GetPixelSize (
    AvnPixelSize* ret
)
{
    return impl_GetPixelSize(ret);
}
inline double IAvnMetalRenderingSession::GetScaling ()
{
    return impl_GetScaling();
}
inline void* IAvnMetalRenderingSession::GetTexture ()
{
    return impl_GetTexture();
}
inline HRESULT IAvnTrayIcon::SetIcon (
    void* data,
    size_t length
)
{
    return impl_SetIcon(data, length);
}
inline HRESULT IAvnTrayIcon::SetMenu (
    const ComPtr<IAvnMenu>& menu
)
{
    return impl_SetMenu(menu._microcom_get());
}
inline HRESULT IAvnTrayIcon::SetIsVisible (
    bool isVisible
)
{
    return impl_SetIsVisible(isVisible);
}
inline HRESULT IAvnTrayIcon::SetToolTipText (
    char* text
)
{
    return impl_SetToolTipText(text);
}
inline HRESULT IAvnTrayIcon::SetIsTemplateIcon (
    bool text
)
{
    return impl_SetIsTemplateIcon(text);
}
inline HRESULT IAvnMenu::InsertItem (
    int index,
    const ComPtr<IAvnMenuItem>& item
)
{
    return impl_InsertItem(index, item._microcom_get());
}
inline HRESULT IAvnMenu::RemoveItem (
    const ComPtr<IAvnMenuItem>& item
)
{
    return impl_RemoveItem(item._microcom_get());
}
inline HRESULT IAvnMenu::SetTitle (
    char* utf8String
)
{
    return impl_SetTitle(utf8String);
}
inline HRESULT IAvnMenu::Clear ()
{
    return impl_Clear();
}
inline bool IAvnPredicateCallback::Evaluate ()
{
    return impl_Evaluate();
}
inline HRESULT IAvnMenuItem::SetSubMenu (
    const ComPtr<IAvnMenu>& menu
)
{
    return impl_SetSubMenu(menu._microcom_get());
}
inline HRESULT IAvnMenuItem::SetTitle (
    char* utf8String
)
{
    return impl_SetTitle(utf8String);
}
inline HRESULT IAvnMenuItem::SetToolTip (
    char* utf8String
)
{
    return impl_SetToolTip(utf8String);
}
inline HRESULT IAvnMenuItem::SetGesture (
    AvnKey key,
    AvnInputModifiers modifiers
)
{
    return impl_SetGesture(key, modifiers);
}
inline HRESULT IAvnMenuItem::SetAction (
    const ComPtr<IAvnPredicateCallback>& predicate,
    const ComPtr<IAvnActionCallback>& callback
)
{
    return impl_SetAction(predicate._microcom_get(), callback._microcom_get());
}
inline HRESULT IAvnMenuItem::SetIsChecked (
    bool isChecked
)
{
    return impl_SetIsChecked(isChecked);
}
inline HRESULT IAvnMenuItem::SetIsVisible (
    bool isVisible
)
{
    return impl_SetIsVisible(isVisible);
}
inline HRESULT IAvnMenuItem::SetToggleType (
    AvnMenuItemToggleType toggleType
)
{
    return impl_SetToggleType(toggleType);
}
inline HRESULT IAvnMenuItem::SetIcon (
    void* data,
    size_t length
)
{
    return impl_SetIcon(data, length);
}
inline void IAvnMenuEvents::NeedsUpdate ()
{
    impl_NeedsUpdate();
}
inline void IAvnMenuEvents::Opening ()
{
    impl_Opening();
}
inline void IAvnMenuEvents::Closed ()
{
    impl_Closed();
}
inline unsigned int IAvnStringArray::GetCount ()
{
    return impl_GetCount();
}
inline HRESULT IAvnStringArray::Get (
    unsigned int index,
    ComPtr<IAvnString>& ppv
)
{
    return impl_Get(index, ppv._microcom_out());
}
inline void IAvnDndResultCallback::OnDragAndDropComplete (
    AvnDragDropEffects effecct
)
{
    impl_OnDragAndDropComplete(effecct);
}
inline void IAvnGCHandleDeallocatorCallback::FreeGCHandle (
    void* handle
)
{
    impl_FreeGCHandle(handle);
}
inline void IAvnDispatcher::Post (
    const ComPtr<IAvnActionCallback>& cb
)
{
    impl_Post(cb._microcom_get());
}
inline HRESULT IAvnNativeControlHost::CreateDefaultChild (
    void* parent,
    void** retOut
)
{
    return impl_CreateDefaultChild(parent, retOut);
}
inline ComPtr<IAvnNativeControlHostTopLevelAttachment> IAvnNativeControlHost::CreateAttachment ()
{
    ComPtr<IAvnNativeControlHostTopLevelAttachment> __microcom_rv;
    __microcom_rv._microcom_attach(impl_CreateAttachment(), true);
    return __microcom_rv;
}
inline void IAvnNativeControlHost::DestroyDefaultChild (
    void* child
)
{
    impl_DestroyDefaultChild(child);
}
inline void* IAvnNativeControlHostTopLevelAttachment::GetParentHandle ()
{
    return impl_GetParentHandle();
}
inline HRESULT IAvnNativeControlHostTopLevelAttachment::InitializeWithChildHandle (
    void* child
)
{
    return impl_InitializeWithChildHandle(child);
}
inline HRESULT IAvnNativeControlHostTopLevelAttachment::AttachTo (
    const ComPtr<IAvnNativeControlHost>& host
)
{
    return impl_AttachTo(host._microcom_get());
}
inline void IAvnNativeControlHostTopLevelAttachment::ShowInBounds (
    float x,
    float y,
    float width,
    float height
)
{
    impl_ShowInBounds(x, y, width, height);
}
inline void IAvnNativeControlHostTopLevelAttachment::HideWithSize (
    float width,
    float height
)
{
    impl_HideWithSize(width, height);
}
inline void IAvnNativeControlHostTopLevelAttachment::ReleaseChild ()
{
    impl_ReleaseChild();
}
inline void IAvnApplicationEvents::FilesOpened (
    const ComPtr<IAvnStringArray>& args
)
{
    impl_FilesOpened(args._microcom_get());
}
inline void IAvnApplicationEvents::UrlsOpened (
    const ComPtr<IAvnStringArray>& urls
)
{
    impl_UrlsOpened(urls._microcom_get());
}
inline AvnShutdownReply IAvnApplicationEvents::TryShutdown (
    bool isOSShutdown
)
{
    return impl_TryShutdown(isOSShutdown);
}
inline void IAvnApplicationEvents::OnReopen ()
{
    impl_OnReopen();
}
inline void IAvnApplicationEvents::OnHide ()
{
    impl_OnHide();
}
inline void IAvnApplicationEvents::OnUnhide ()
{
    impl_OnUnhide();
}
inline void IAvnApplicationEvents::OnActivate ()
{
    impl_OnActivate();
}
inline void IAvnApplicationEvents::OnDeactivate ()
{
    impl_OnDeactivate();
}
inline void IAvnApplicationEvents::OnTerminating ()
{
    impl_OnTerminating();
}
inline HRESULT IAvnApplicationCommands::UnhideApp ()
{
    return impl_UnhideApp();
}
inline HRESULT IAvnApplicationCommands::HideApp ()
{
    return impl_HideApp();
}
inline HRESULT IAvnApplicationCommands::ShowAll ()
{
    return impl_ShowAll();
}
inline HRESULT IAvnApplicationCommands::HideOthers ()
{
    return impl_HideOthers();
}
inline ComPtr<IAvnAutomationNode> IAvnAutomationPeer::GetNode ()
{
    ComPtr<IAvnAutomationNode> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetNode(), true);
    return __microcom_rv;
}
inline void IAvnAutomationPeer::SetNode (
    const ComPtr<IAvnAutomationNode>& node
)
{
    impl_SetNode(node._microcom_get());
}
inline ComPtr<IAvnString> IAvnAutomationPeer::GetAcceleratorKey ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetAcceleratorKey(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnString> IAvnAutomationPeer::GetAccessKey ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetAccessKey(), true);
    return __microcom_rv;
}
inline AvnAutomationControlType IAvnAutomationPeer::GetAutomationControlType ()
{
    return impl_GetAutomationControlType();
}
inline ComPtr<IAvnString> IAvnAutomationPeer::GetAutomationId ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetAutomationId(), true);
    return __microcom_rv;
}
inline AvnRect IAvnAutomationPeer::GetBoundingRectangle ()
{
    return impl_GetBoundingRectangle();
}
inline ComPtr<IAvnAutomationPeerArray> IAvnAutomationPeer::GetChildren ()
{
    ComPtr<IAvnAutomationPeerArray> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetChildren(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnString> IAvnAutomationPeer::GetClassName ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetClassName(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::GetLabeledBy ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetLabeledBy(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnString> IAvnAutomationPeer::GetName ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetName(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::GetParent ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetParent(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::GetTemplatedParent ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetTemplatedParent(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::GetVisualRoot ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetVisualRoot(), true);
    return __microcom_rv;
}
inline bool IAvnAutomationPeer::HasKeyboardFocus ()
{
    return impl_HasKeyboardFocus();
}
inline bool IAvnAutomationPeer::IsContentElement ()
{
    return impl_IsContentElement();
}
inline bool IAvnAutomationPeer::IsControlElement ()
{
    return impl_IsControlElement();
}
inline bool IAvnAutomationPeer::IsEnabled ()
{
    return impl_IsEnabled();
}
inline bool IAvnAutomationPeer::IsKeyboardFocusable ()
{
    return impl_IsKeyboardFocusable();
}
inline void IAvnAutomationPeer::SetFocus ()
{
    impl_SetFocus();
}
inline bool IAvnAutomationPeer::ShowContextMenu ()
{
    return impl_ShowContextMenu();
}
inline bool IAvnAutomationPeer::HasContextMenu ()
{
    return impl_HasContextMenu();
}
inline void IAvnAutomationPeer::BringIntoView ()
{
    impl_BringIntoView();
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::GetRootPeer ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetRootPeer(), true);
    return __microcom_rv;
}
inline bool IAvnAutomationPeer::IsInteropPeer ()
{
    return impl_IsInteropPeer();
}
inline void* IAvnAutomationPeer::InteropPeer_GetNativeControlHandle ()
{
    return impl_InteropPeer_GetNativeControlHandle();
}
inline bool IAvnAutomationPeer::IsRootProvider ()
{
    return impl_IsRootProvider();
}
inline ComPtr<IAvnWindowBase> IAvnAutomationPeer::RootProvider_GetWindow ()
{
    ComPtr<IAvnWindowBase> __microcom_rv;
    __microcom_rv._microcom_attach(impl_RootProvider_GetWindow(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::RootProvider_GetFocus ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_RootProvider_GetFocus(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::RootProvider_GetPeerFromPoint (
    AvnPoint point
)
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_RootProvider_GetPeerFromPoint(point), true);
    return __microcom_rv;
}
inline bool IAvnAutomationPeer::IsEmbeddedRootProvider ()
{
    return impl_IsEmbeddedRootProvider();
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::EmbeddedRootProvider_GetFocus ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_EmbeddedRootProvider_GetFocus(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::EmbeddedRootProvider_GetPeerFromPoint (
    AvnPoint point
)
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_EmbeddedRootProvider_GetPeerFromPoint(point), true);
    return __microcom_rv;
}
inline bool IAvnAutomationPeer::IsExpandCollapseProvider ()
{
    return impl_IsExpandCollapseProvider();
}
inline bool IAvnAutomationPeer::ExpandCollapseProvider_GetIsExpanded ()
{
    return impl_ExpandCollapseProvider_GetIsExpanded();
}
inline bool IAvnAutomationPeer::ExpandCollapseProvider_GetShowsMenu ()
{
    return impl_ExpandCollapseProvider_GetShowsMenu();
}
inline void IAvnAutomationPeer::ExpandCollapseProvider_Expand ()
{
    impl_ExpandCollapseProvider_Expand();
}
inline void IAvnAutomationPeer::ExpandCollapseProvider_Collapse ()
{
    impl_ExpandCollapseProvider_Collapse();
}
inline bool IAvnAutomationPeer::IsInvokeProvider ()
{
    return impl_IsInvokeProvider();
}
inline void IAvnAutomationPeer::InvokeProvider_Invoke ()
{
    impl_InvokeProvider_Invoke();
}
inline bool IAvnAutomationPeer::IsRangeValueProvider ()
{
    return impl_IsRangeValueProvider();
}
inline double IAvnAutomationPeer::RangeValueProvider_GetValue ()
{
    return impl_RangeValueProvider_GetValue();
}
inline double IAvnAutomationPeer::RangeValueProvider_GetMinimum ()
{
    return impl_RangeValueProvider_GetMinimum();
}
inline double IAvnAutomationPeer::RangeValueProvider_GetMaximum ()
{
    return impl_RangeValueProvider_GetMaximum();
}
inline double IAvnAutomationPeer::RangeValueProvider_GetSmallChange ()
{
    return impl_RangeValueProvider_GetSmallChange();
}
inline double IAvnAutomationPeer::RangeValueProvider_GetLargeChange ()
{
    return impl_RangeValueProvider_GetLargeChange();
}
inline void IAvnAutomationPeer::RangeValueProvider_SetValue (
    double value
)
{
    impl_RangeValueProvider_SetValue(value);
}
inline bool IAvnAutomationPeer::RangeValueProvider_IsReadOnly ()
{
    return impl_RangeValueProvider_IsReadOnly();
}
inline bool IAvnAutomationPeer::IsSelectionItemProvider ()
{
    return impl_IsSelectionItemProvider();
}
inline bool IAvnAutomationPeer::SelectionItemProvider_IsSelected ()
{
    return impl_SelectionItemProvider_IsSelected();
}
inline void IAvnAutomationPeer::SelectionItemProvider_Select ()
{
    impl_SelectionItemProvider_Select();
}
inline void IAvnAutomationPeer::SelectionItemProvider_AddToSelection ()
{
    impl_SelectionItemProvider_AddToSelection();
}
inline void IAvnAutomationPeer::SelectionItemProvider_RemoveFromSelection ()
{
    impl_SelectionItemProvider_RemoveFromSelection();
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::SelectionItemProvider_GetSelectionContainer ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_SelectionItemProvider_GetSelectionContainer(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::ScrollProvider_GetHorizontalScrollBar ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_ScrollProvider_GetHorizontalScrollBar(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnAutomationPeer> IAvnAutomationPeer::ScrollProvider_GetVerticalScrollBar ()
{
    ComPtr<IAvnAutomationPeer> __microcom_rv;
    __microcom_rv._microcom_attach(impl_ScrollProvider_GetVerticalScrollBar(), true);
    return __microcom_rv;
}
inline bool IAvnAutomationPeer::IsToggleProvider ()
{
    return impl_IsToggleProvider();
}
inline int IAvnAutomationPeer::ToggleProvider_GetToggleState ()
{
    return impl_ToggleProvider_GetToggleState();
}
inline void IAvnAutomationPeer::ToggleProvider_Toggle ()
{
    impl_ToggleProvider_Toggle();
}
inline bool IAvnAutomationPeer::IsValueProvider ()
{
    return impl_IsValueProvider();
}
inline ComPtr<IAvnString> IAvnAutomationPeer::ValueProvider_GetValue ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_ValueProvider_GetValue(), true);
    return __microcom_rv;
}
inline void IAvnAutomationPeer::ValueProvider_SetValue (
    const char* value
)
{
    impl_ValueProvider_SetValue(value);
}
inline bool IAvnAutomationPeer::ValueProvider_IsReadOnly ()
{
    return impl_ValueProvider_IsReadOnly();
}
inline ComPtr<IAvnString> IAvnAutomationPeer::GetHelpText ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetHelpText(), true);
    return __microcom_rv;
}
inline ComPtr<IAvnString> IAvnAutomationPeer::GetPlaceholderText ()
{
    ComPtr<IAvnString> __microcom_rv;
    __microcom_rv._microcom_attach(impl_GetPlaceholderText(), true);
    return __microcom_rv;
}
inline AvnLandmarkType IAvnAutomationPeer::GetLandmarkType ()
{
    return impl_GetLandmarkType();
}
inline int IAvnAutomationPeer::GetHeadingLevel ()
{
    return impl_GetHeadingLevel();
}
inline bool IAvnAutomationPeer::IsPassword ()
{
    return impl_IsPassword();
}
inline AvnLiveSetting IAvnAutomationPeer::GetLiveSetting ()
{
    return impl_GetLiveSetting();
}
inline unsigned int IAvnAutomationPeerArray::GetCount ()
{
    return impl_GetCount();
}
inline HRESULT IAvnAutomationPeerArray::Get (
    unsigned int index,
    ComPtr<IAvnAutomationPeer>& ppv
)
{
    return impl_Get(index, ppv._microcom_out());
}
inline void IAvnAutomationNode::Dispose ()
{
    impl_Dispose();
}
inline void IAvnAutomationNode::ChildrenChanged ()
{
    impl_ChildrenChanged();
}
inline void IAvnAutomationNode::PropertyChanged (
    AvnAutomationProperty property
)
{
    impl_PropertyChanged(property);
}
inline void IAvnAutomationNode::FocusChanged ()
{
    impl_FocusChanged();
}
inline AvnPlatformThemeVariant IAvnPlatformSettings::GetPlatformTheme ()
{
    return impl_GetPlatformTheme();
}
inline unsigned int IAvnPlatformSettings::GetAccentColor ()
{
    return impl_GetAccentColor();
}
inline void IAvnPlatformSettings::RegisterColorsChange (
    const ComPtr<IAvnActionCallback>& callback
)
{
    impl_RegisterColorsChange(callback._microcom_get());
}
inline HRESULT IAvnPlatformSettings::GetPreferredLanguage (
    ComPtr<IAvnString>& ret
)
{
    return impl_GetPreferredLanguage(ret._microcom_out());
}
inline void IAvnPlatformSettings::RegisterLanguageChange (
    const ComPtr<IAvnActionCallback>& callback
)
{
    impl_RegisterLanguageChange(callback._microcom_get());
}
inline void IAvnPlatformBehaviorInhibition::SetInhibitAppSleep (
    bool inhibitAppSleep,
    char* reason
)
{
    impl_SetInhibitAppSleep(inhibitAppSleep, reason);
}
inline int IAvnPlatformRenderTimer::RegisterTick (
    const ComPtr<IAvnActionCallback>& callback
)
{
    return impl_RegisterTick(callback._microcom_get());
}
inline void IAvnPlatformRenderTimer::Start ()
{
    impl_Start();
}
inline void IAvnPlatformRenderTimer::Stop ()
{
    impl_Stop();
}
inline bool IAvnPlatformRenderTimer::RunsInBackground ()
{
    return impl_RunsInBackground();
}
template<>
struct MicroComImpl<IAvaloniaNativeFactory> : public MicroComImplBase<IAvaloniaNativeFactory>, public IAvaloniaNativeFactory
{
    virtual HRESULT Initialize (
        const ComPtr<IAvnGCHandleDeallocatorCallback>& deallocator,
        const ComPtr<IAvnApplicationEvents>& appCb,
        const ComPtr<IAvnDispatcher>& dispatcher
    ) = 0;
    virtual ComPtr<IAvnMacOptions> GetMacOptions () = 0;
    virtual HRESULT CreateTopLevel (
        const ComPtr<IAvnTopLevelEvents>& cb,
        ComPtr<IAvnTopLevel>& ppv
    ) = 0;
    virtual HRESULT CreateWindow (
        const ComPtr<IAvnWindowEvents>& cb,
        ComPtr<IAvnWindow>& ppv
    ) = 0;
    virtual HRESULT CreatePopup (
        const ComPtr<IAvnWindowEvents>& cb,
        ComPtr<IAvnPopup>& ppv
    ) = 0;
    virtual HRESULT CreatePlatformThreadingInterface (
        ComPtr<IAvnPlatformThreadingInterface>& ppv
    ) = 0;
    virtual HRESULT CreateStorageProvider (
        ComPtr<IAvnStorageProvider>& ppv
    ) = 0;
    virtual HRESULT CreateScreens (
        const ComPtr<IAvnScreenEvents>& cb,
        ComPtr<IAvnScreens>& ppv
    ) = 0;
    virtual HRESULT CreateClipboard (
        ComPtr<IAvnClipboard>& ppv
    ) = 0;
    virtual HRESULT CreateCursorFactory (
        ComPtr<IAvnCursorFactory>& ppv
    ) = 0;
    virtual HRESULT ObtainGlDisplay (
        ComPtr<IAvnGlDisplay>& ppv
    ) = 0;
    virtual HRESULT ObtainMetalDisplay (
        ComPtr<IAvnMetalDisplay>& ppv
    ) = 0;
    virtual HRESULT SetAppMenu (
        const ComPtr<IAvnMenu>& menu
    ) = 0;
    virtual HRESULT SetServicesMenu (
        const ComPtr<IAvnMenu>& menu
    ) = 0;
    virtual HRESULT CreateMenu (
        const ComPtr<IAvnMenuEvents>& cb,
        ComPtr<IAvnMenu>& ppv
    ) = 0;
    virtual HRESULT CreateMenuItem (
        ComPtr<IAvnMenuItem>& ppv
    ) = 0;
    virtual HRESULT CreateMenuItemSeparator (
        ComPtr<IAvnMenuItem>& ppv
    ) = 0;
    virtual HRESULT CreateTrayIcon (
        ComPtr<IAvnTrayIcon>& ppv
    ) = 0;
    virtual HRESULT CreateApplicationCommands (
        ComPtr<IAvnApplicationCommands>& ppv
    ) = 0;
    virtual HRESULT CreatePlatformSettings (
        ComPtr<IAvnPlatformSettings>& ppv
    ) = 0;
    virtual HRESULT CreatePlatformBehaviorInhibition (
        ComPtr<IAvnPlatformBehaviorInhibition>& ppv
    ) = 0;
    virtual HRESULT CreatePlatformRenderTimer (
        ComPtr<IAvnPlatformRenderTimer>& ppv
    ) = 0;
    virtual HRESULT ImportMTLSharedEvent (
        void* idMtlSharedEvent,
        ComPtr<IAvnMTLSharedEvent>& ppv
    ) = 0;
    virtual HRESULT CreateMemoryManagementHelper (
        ComPtr<IAvnNativeObjectsMemoryManagement>& ppv
    ) = 0;
    virtual HRESULT SetDockMenu (
        const ComPtr<IAvnMenu>& menu
    ) = 0;
    HRESULT impl_Initialize (
        IAvnGCHandleDeallocatorCallback* deallocator,
        IAvnApplicationEvents* appCb,
        IAvnDispatcher* dispatcher
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnGCHandleDeallocatorCallback> __microcom_deallocator;
        __microcom_deallocator._microcom_attach(deallocator, false);
        ComPtr<IAvnApplicationEvents> __microcom_appCb;
        __microcom_appCb._microcom_attach(appCb, false);
        ComPtr<IAvnDispatcher> __microcom_dispatcher;
        __microcom_dispatcher._microcom_attach(dispatcher, false);
        return Initialize(__microcom_deallocator, __microcom_appCb, __microcom_dispatcher);
    }
    IAvnMacOptions* impl_GetMacOptions () final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        return GetMacOptions()._microcom_detach();
    }
    HRESULT impl_CreateTopLevel (
        IAvnTopLevelEvents* cb,
        IAvnTopLevel** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnTopLevelEvents> __microcom_cb;
        __microcom_cb._microcom_attach(cb, false);
        ComPtr<IAvnTopLevel> __microcom_ppv;
        auto __microcom_r = CreateTopLevel(__microcom_cb, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateWindow (
        IAvnWindowEvents* cb,
        IAvnWindow** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnWindowEvents> __microcom_cb;
        __microcom_cb._microcom_attach(cb, false);
        ComPtr<IAvnWindow> __microcom_ppv;
        auto __microcom_r = CreateWindow(__microcom_cb, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreatePopup (
        IAvnWindowEvents* cb,
        IAvnPopup** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnWindowEvents> __microcom_cb;
        __microcom_cb._microcom_attach(cb, false);
        ComPtr<IAvnPopup> __microcom_ppv;
        auto __microcom_r = CreatePopup(__microcom_cb, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreatePlatformThreadingInterface (
        IAvnPlatformThreadingInterface** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnPlatformThreadingInterface> __microcom_ppv;
        auto __microcom_r = CreatePlatformThreadingInterface(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateStorageProvider (
        IAvnStorageProvider** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnStorageProvider> __microcom_ppv;
        auto __microcom_r = CreateStorageProvider(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateScreens (
        IAvnScreenEvents* cb,
        IAvnScreens** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnScreenEvents> __microcom_cb;
        __microcom_cb._microcom_attach(cb, false);
        ComPtr<IAvnScreens> __microcom_ppv;
        auto __microcom_r = CreateScreens(__microcom_cb, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateClipboard (
        IAvnClipboard** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnClipboard> __microcom_ppv;
        auto __microcom_r = CreateClipboard(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateCursorFactory (
        IAvnCursorFactory** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnCursorFactory> __microcom_ppv;
        auto __microcom_r = CreateCursorFactory(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_ObtainGlDisplay (
        IAvnGlDisplay** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnGlDisplay> __microcom_ppv;
        auto __microcom_r = ObtainGlDisplay(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_ObtainMetalDisplay (
        IAvnMetalDisplay** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMetalDisplay> __microcom_ppv;
        auto __microcom_r = ObtainMetalDisplay(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_SetAppMenu (
        IAvnMenu* menu
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMenu> __microcom_menu;
        __microcom_menu._microcom_attach(menu, false);
        return SetAppMenu(__microcom_menu);
    }
    HRESULT impl_SetServicesMenu (
        IAvnMenu* menu
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMenu> __microcom_menu;
        __microcom_menu._microcom_attach(menu, false);
        return SetServicesMenu(__microcom_menu);
    }
    HRESULT impl_CreateMenu (
        IAvnMenuEvents* cb,
        IAvnMenu** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMenuEvents> __microcom_cb;
        __microcom_cb._microcom_attach(cb, false);
        ComPtr<IAvnMenu> __microcom_ppv;
        auto __microcom_r = CreateMenu(__microcom_cb, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateMenuItem (
        IAvnMenuItem** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMenuItem> __microcom_ppv;
        auto __microcom_r = CreateMenuItem(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateMenuItemSeparator (
        IAvnMenuItem** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMenuItem> __microcom_ppv;
        auto __microcom_r = CreateMenuItemSeparator(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateTrayIcon (
        IAvnTrayIcon** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnTrayIcon> __microcom_ppv;
        auto __microcom_r = CreateTrayIcon(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateApplicationCommands (
        IAvnApplicationCommands** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnApplicationCommands> __microcom_ppv;
        auto __microcom_r = CreateApplicationCommands(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreatePlatformSettings (
        IAvnPlatformSettings** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnPlatformSettings> __microcom_ppv;
        auto __microcom_r = CreatePlatformSettings(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreatePlatformBehaviorInhibition (
        IAvnPlatformBehaviorInhibition** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnPlatformBehaviorInhibition> __microcom_ppv;
        auto __microcom_r = CreatePlatformBehaviorInhibition(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreatePlatformRenderTimer (
        IAvnPlatformRenderTimer** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnPlatformRenderTimer> __microcom_ppv;
        auto __microcom_r = CreatePlatformRenderTimer(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_ImportMTLSharedEvent (
        void* idMtlSharedEvent,
        IAvnMTLSharedEvent** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMTLSharedEvent> __microcom_ppv;
        auto __microcom_r = ImportMTLSharedEvent(idMtlSharedEvent, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateMemoryManagementHelper (
        IAvnNativeObjectsMemoryManagement** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnNativeObjectsMemoryManagement> __microcom_ppv;
        auto __microcom_r = CreateMemoryManagementHelper(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_SetDockMenu (
        IAvnMenu* menu
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvaloniaNativeFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvaloniaNativeFactory*>(this), false);
        ComPtr<IAvnMenu> __microcom_menu;
        __microcom_menu._microcom_attach(menu, false);
        return SetDockMenu(__microcom_menu);
    }
};
template<>
struct MicroComImpl<IAvnString> : public MicroComImplBase<IAvnString>, public IAvnString
{
    virtual HRESULT Pointer (
        void** retOut
    ) = 0;
    virtual HRESULT Length (
        int* ret
    ) = 0;
    HRESULT impl_Pointer (
        void** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnString> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnString*>(this), false);
        return Pointer(retOut);
    }
    HRESULT impl_Length (
        int* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnString> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnString*>(this), false);
        return Length(ret);
    }
};
template<>
struct MicroComImpl<IAvnTopLevel> : public MicroComImplBase<IAvnTopLevel>, public virtual IAvnTopLevel
{
    virtual HRESULT GetClientSize (
        AvnSize* ret
    ) = 0;
    virtual HRESULT GetScaling (
        double* ret
    ) = 0;
    virtual HRESULT Invalidate () = 0;
    virtual HRESULT PointToClient (
        AvnPoint point,
        AvnPoint* ret
    ) = 0;
    virtual HRESULT PointToScreen (
        AvnPoint point,
        AvnPoint* ret
    ) = 0;
    virtual HRESULT SetCursor (
        const ComPtr<IAvnCursor>& cursor
    ) = 0;
    virtual HRESULT CreateGlRenderTarget (
        const ComPtr<IAvnGlContext>& context,
        ComPtr<IAvnGlSurfaceRenderTarget>& ret
    ) = 0;
    virtual HRESULT CreateSoftwareRenderTarget (
        ComPtr<IAvnSoftwareRenderTarget>& ret
    ) = 0;
    virtual HRESULT CreateMetalRenderTarget (
        const ComPtr<IAvnMetalDevice>& device,
        ComPtr<IAvnMetalRenderTarget>& ret
    ) = 0;
    virtual HRESULT ObtainNSViewHandle (
        void** retOut
    ) = 0;
    virtual HRESULT ObtainNSViewHandleRetained (
        void** retOut
    ) = 0;
    virtual HRESULT CreateNativeControlHost (
        ComPtr<IAvnNativeControlHost>& retOut
    ) = 0;
    virtual HRESULT GetInputMethod (
        ComPtr<IAvnTextInputMethod>& ppv
    ) = 0;
    virtual HRESULT SetTransparencyMode (
        AvnWindowTransparencyMode mode
    ) = 0;
    virtual HRESULT GetCurrentDisplayId (
        unsigned int* ret
    ) = 0;
    virtual HRESULT BeginDragAndDropOperation (
        AvnDragDropEffects effects,
        AvnPoint point,
        const ComPtr<IAvnClipboardDataSource>& source,
        const ComPtr<IAvnDndResultCallback>& callback,
        void* sourceHandle
    ) = 0;
    HRESULT impl_GetClientSize (
        AvnSize* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return GetClientSize(ret);
    }
    HRESULT impl_GetScaling (
        double* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return GetScaling(ret);
    }
    HRESULT impl_Invalidate () final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return Invalidate();
    }
    HRESULT impl_PointToClient (
        AvnPoint point,
        AvnPoint* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return PointToClient(point, ret);
    }
    HRESULT impl_PointToScreen (
        AvnPoint point,
        AvnPoint* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return PointToScreen(point, ret);
    }
    HRESULT impl_SetCursor (
        IAvnCursor* cursor
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        ComPtr<IAvnCursor> __microcom_cursor;
        __microcom_cursor._microcom_attach(cursor, false);
        return SetCursor(__microcom_cursor);
    }
    HRESULT impl_CreateGlRenderTarget (
        IAvnGlContext* context,
        IAvnGlSurfaceRenderTarget** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        ComPtr<IAvnGlContext> __microcom_context;
        __microcom_context._microcom_attach(context, false);
        ComPtr<IAvnGlSurfaceRenderTarget> __microcom_ret;
        auto __microcom_r = CreateGlRenderTarget(__microcom_context, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateSoftwareRenderTarget (
        IAvnSoftwareRenderTarget** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        ComPtr<IAvnSoftwareRenderTarget> __microcom_ret;
        auto __microcom_r = CreateSoftwareRenderTarget(__microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateMetalRenderTarget (
        IAvnMetalDevice* device,
        IAvnMetalRenderTarget** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        ComPtr<IAvnMetalDevice> __microcom_device;
        __microcom_device._microcom_attach(device, false);
        ComPtr<IAvnMetalRenderTarget> __microcom_ret;
        auto __microcom_r = CreateMetalRenderTarget(__microcom_device, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_ObtainNSViewHandle (
        void** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return ObtainNSViewHandle(retOut);
    }
    HRESULT impl_ObtainNSViewHandleRetained (
        void** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return ObtainNSViewHandleRetained(retOut);
    }
    HRESULT impl_CreateNativeControlHost (
        IAvnNativeControlHost** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        ComPtr<IAvnNativeControlHost> __microcom_retOut;
        auto __microcom_r = CreateNativeControlHost(__microcom_retOut);
        if (retOut) *retOut = __microcom_retOut._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetInputMethod (
        IAvnTextInputMethod** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        ComPtr<IAvnTextInputMethod> __microcom_ppv;
        auto __microcom_r = GetInputMethod(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_SetTransparencyMode (
        AvnWindowTransparencyMode mode
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return SetTransparencyMode(mode);
    }
    HRESULT impl_GetCurrentDisplayId (
        unsigned int* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        return GetCurrentDisplayId(ret);
    }
    HRESULT impl_BeginDragAndDropOperation (
        AvnDragDropEffects effects,
        AvnPoint point,
        IAvnClipboardDataSource* source,
        IAvnDndResultCallback* callback,
        void* sourceHandle
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevel> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevel*>(this), false);
        ComPtr<IAvnClipboardDataSource> __microcom_source;
        __microcom_source._microcom_attach(source, false);
        ComPtr<IAvnDndResultCallback> __microcom_callback;
        __microcom_callback._microcom_attach(callback, false);
        return BeginDragAndDropOperation(effects, point, __microcom_source, __microcom_callback, sourceHandle);
    }
};
template<>
struct MicroComImpl<IAvnWindowBase> : public MicroComImplBase<IAvnWindowBase>, public virtual IAvnWindowBase, public virtual MicroComImpl<IAvnTopLevel>
{
    virtual HRESULT GetFrameSize (
        AvnSize* result
    ) = 0;
    virtual HRESULT SetFrameThemeVariant (
        AvnPlatformThemeVariant mode
    ) = 0;
    virtual HRESULT SetParent (
        const ComPtr<IAvnWindowBase>& parent
    ) = 0;
    virtual HRESULT Show (
        bool activate,
        bool isDialog
    ) = 0;
    virtual HRESULT Hide () = 0;
    virtual HRESULT Close () = 0;
    virtual HRESULT Activate () = 0;
    virtual HRESULT SetMinMaxSize (
        AvnSize minSize,
        AvnSize maxSize
    ) = 0;
    virtual HRESULT Resize (
        double width,
        double height,
        AvnPlatformResizeReason reason
    ) = 0;
    virtual HRESULT BeginMoveDrag () = 0;
    virtual HRESULT BeginResizeDrag (
        AvnWindowEdge edge
    ) = 0;
    virtual HRESULT GetPosition (
        AvnPoint* ret
    ) = 0;
    virtual HRESULT SetPosition (
        AvnPoint point
    ) = 0;
    virtual HRESULT SetTopMost (
        bool value
    ) = 0;
    virtual HRESULT SetMainMenu (
        const ComPtr<IAvnMenu>& menu
    ) = 0;
    virtual HRESULT ObtainNSWindowHandle (
        void** retOut
    ) = 0;
    virtual HRESULT ObtainNSWindowHandleRetained (
        void** retOut
    ) = 0;
    HRESULT impl_GetFrameSize (
        AvnSize* result
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return GetFrameSize(result);
    }
    HRESULT impl_SetFrameThemeVariant (
        AvnPlatformThemeVariant mode
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return SetFrameThemeVariant(mode);
    }
    HRESULT impl_SetParent (
        IAvnWindowBase* parent
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        ComPtr<IAvnWindowBase> __microcom_parent;
        __microcom_parent._microcom_attach(parent, false);
        return SetParent(__microcom_parent);
    }
    HRESULT impl_Show (
        bool activate,
        bool isDialog
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return Show(activate, isDialog);
    }
    HRESULT impl_Hide () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return Hide();
    }
    HRESULT impl_Close () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return Close();
    }
    HRESULT impl_Activate () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return Activate();
    }
    HRESULT impl_SetMinMaxSize (
        AvnSize minSize,
        AvnSize maxSize
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return SetMinMaxSize(minSize, maxSize);
    }
    HRESULT impl_Resize (
        double width,
        double height,
        AvnPlatformResizeReason reason
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return Resize(width, height, reason);
    }
    HRESULT impl_BeginMoveDrag () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return BeginMoveDrag();
    }
    HRESULT impl_BeginResizeDrag (
        AvnWindowEdge edge
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return BeginResizeDrag(edge);
    }
    HRESULT impl_GetPosition (
        AvnPoint* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return GetPosition(ret);
    }
    HRESULT impl_SetPosition (
        AvnPoint point
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return SetPosition(point);
    }
    HRESULT impl_SetTopMost (
        bool value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return SetTopMost(value);
    }
    HRESULT impl_SetMainMenu (
        IAvnMenu* menu
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        ComPtr<IAvnMenu> __microcom_menu;
        __microcom_menu._microcom_attach(menu, false);
        return SetMainMenu(__microcom_menu);
    }
    HRESULT impl_ObtainNSWindowHandle (
        void** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return ObtainNSWindowHandle(retOut);
    }
    HRESULT impl_ObtainNSWindowHandleRetained (
        void** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBase> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBase*>(this), false);
        return ObtainNSWindowHandleRetained(retOut);
    }
};
template<>
struct MicroComImpl<IAvnPopup> : public MicroComImplBase<IAvnPopup>, public IAvnPopup, public virtual MicroComImpl<IAvnWindowBase>
{
    virtual HRESULT SetHitTestVisible (
        bool value
    ) = 0;
    HRESULT impl_SetHitTestVisible (
        bool value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPopup> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPopup*>(this), false);
        return SetHitTestVisible(value);
    }
};
template<>
struct MicroComImpl<IAvnWindow> : public MicroComImplBase<IAvnWindow>, public IAvnWindow, public virtual MicroComImpl<IAvnWindowBase>
{
    virtual HRESULT SetEnabled (
        bool enable
    ) = 0;
    virtual HRESULT SetCanResize (
        bool value
    ) = 0;
    virtual HRESULT SetCanMinimize (
        bool value
    ) = 0;
    virtual HRESULT SetCanMaximize (
        bool value
    ) = 0;
    virtual HRESULT SetDecorations (
        SystemDecorations value
    ) = 0;
    virtual HRESULT SetTitle (
        char* utf8Title
    ) = 0;
    virtual HRESULT SetTitleBarColor (
        AvnColor color
    ) = 0;
    virtual HRESULT SetWindowState (
        AvnWindowState state
    ) = 0;
    virtual HRESULT GetWindowState (
        AvnWindowState* ret
    ) = 0;
    virtual HRESULT TakeFocusFromChildren () = 0;
    virtual HRESULT SetExtendClientArea (
        bool enable
    ) = 0;
    virtual HRESULT GetExtendTitleBarHeight (
        double* ret
    ) = 0;
    virtual HRESULT SetExtendTitleBarHeight (
        double value
    ) = 0;
    virtual HRESULT GetWindowZOrder (
        long* ret
    ) = 0;
    HRESULT impl_SetEnabled (
        bool enable
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetEnabled(enable);
    }
    HRESULT impl_SetCanResize (
        bool value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetCanResize(value);
    }
    HRESULT impl_SetCanMinimize (
        bool value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetCanMinimize(value);
    }
    HRESULT impl_SetCanMaximize (
        bool value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetCanMaximize(value);
    }
    HRESULT impl_SetDecorations (
        SystemDecorations value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetDecorations(value);
    }
    HRESULT impl_SetTitle (
        char* utf8Title
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetTitle(utf8Title);
    }
    HRESULT impl_SetTitleBarColor (
        AvnColor color
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetTitleBarColor(color);
    }
    HRESULT impl_SetWindowState (
        AvnWindowState state
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetWindowState(state);
    }
    HRESULT impl_GetWindowState (
        AvnWindowState* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return GetWindowState(ret);
    }
    HRESULT impl_TakeFocusFromChildren () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return TakeFocusFromChildren();
    }
    HRESULT impl_SetExtendClientArea (
        bool enable
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetExtendClientArea(enable);
    }
    HRESULT impl_GetExtendTitleBarHeight (
        double* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return GetExtendTitleBarHeight(ret);
    }
    HRESULT impl_SetExtendTitleBarHeight (
        double value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return SetExtendTitleBarHeight(value);
    }
    HRESULT impl_GetWindowZOrder (
        long* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindow> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindow*>(this), false);
        return GetWindowZOrder(ret);
    }
};
template<>
struct MicroComImpl<IAvnTopLevelEvents> : public MicroComImplBase<IAvnTopLevelEvents>, public IAvnTopLevelEvents
{
    virtual void Closed () = 0;
    virtual HRESULT Paint () = 0;
    virtual void Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    ) = 0;
    virtual void RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    ) = 0;
    virtual bool RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        const ComPtr<IAvnString>& keyText,
        const ComPtr<IAvnString>& alternateKeyText,
        AvnKeyEventInfo info
    ) = 0;
    virtual bool RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    ) = 0;
    virtual void ScalingChanged (
        double scaling
    ) = 0;
    virtual void LostFocus () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetAutomationPeer () = 0;
    virtual AvnDragDropEffects DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        const ComPtr<IAvnClipboard>& clipboard,
        void* dataTransferHandle
    ) = 0;
    void impl_Closed () final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        Closed();
    }
    HRESULT impl_Paint () final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        return Paint();
    }
    void impl_Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        Resized(size, reason);
    }
    void impl_RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        RawMouseEvent(type, deviceType, timeStamp, modifiers, point, delta, pressure, pressureStage, xTilt, yTilt, phase, momentumPhase, rawDelta, hasPreciseScrollingDeltas);
    }
    bool impl_RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        IAvnString* keyText,
        IAvnString* alternateKeyText,
        AvnKeyEventInfo info
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        ComPtr<IAvnString> __microcom_keyText;
        __microcom_keyText._microcom_attach(keyText, false);
        ComPtr<IAvnString> __microcom_alternateKeyText;
        __microcom_alternateKeyText._microcom_attach(alternateKeyText, false);
        return RawKeyEvent(type, timeStamp, modifiers, key, physicalKey, keySymbol, __microcom_keyText, __microcom_alternateKeyText, info);
    }
    bool impl_RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        return RawTextInputEvent(timeStamp, text);
    }
    void impl_ScalingChanged (
        double scaling
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        ScalingChanged(scaling);
    }
    void impl_LostFocus () final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        LostFocus();
    }
    IAvnAutomationPeer* impl_GetAutomationPeer () final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        return GetAutomationPeer()._microcom_detach();
    }
    AvnDragDropEffects impl_DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        IAvnClipboard* clipboard,
        void* dataTransferHandle
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTopLevelEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTopLevelEvents*>(this), false);
        ComPtr<IAvnClipboard> __microcom_clipboard;
        __microcom_clipboard._microcom_attach(clipboard, false);
        return DragEvent(type, position, modifiers, effects, __microcom_clipboard, dataTransferHandle);
    }
};
template<>
struct MicroComImpl<IAvnWindowBaseEvents> : public MicroComImplBase<IAvnWindowBaseEvents>, public IAvnWindowBaseEvents
{
    virtual void Activated () = 0;
    virtual void Deactivated () = 0;
    virtual void PositionChanged (
        AvnPoint position
    ) = 0;
    virtual void Closed () = 0;
    virtual HRESULT Paint () = 0;
    virtual void Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    ) = 0;
    virtual void RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    ) = 0;
    virtual bool RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        const ComPtr<IAvnString>& keyText,
        const ComPtr<IAvnString>& alternateKeyText,
        AvnKeyEventInfo info
    ) = 0;
    virtual bool RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    ) = 0;
    virtual void ScalingChanged (
        double scaling
    ) = 0;
    virtual void LostFocus () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetAutomationPeer () = 0;
    virtual AvnDragDropEffects DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        const ComPtr<IAvnClipboard>& clipboard,
        void* dataTransferHandle
    ) = 0;
    void impl_Activated () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        Activated();
    }
    void impl_Deactivated () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        Deactivated();
    }
    void impl_PositionChanged (
        AvnPoint position
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        PositionChanged(position);
    }
    void impl_Closed () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        Closed();
    }
    HRESULT impl_Paint () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        return Paint();
    }
    void impl_Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        Resized(size, reason);
    }
    void impl_RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        RawMouseEvent(type, deviceType, timeStamp, modifiers, point, delta, pressure, pressureStage, xTilt, yTilt, phase, momentumPhase, rawDelta, hasPreciseScrollingDeltas);
    }
    bool impl_RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        IAvnString* keyText,
        IAvnString* alternateKeyText,
        AvnKeyEventInfo info
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        ComPtr<IAvnString> __microcom_keyText;
        __microcom_keyText._microcom_attach(keyText, false);
        ComPtr<IAvnString> __microcom_alternateKeyText;
        __microcom_alternateKeyText._microcom_attach(alternateKeyText, false);
        return RawKeyEvent(type, timeStamp, modifiers, key, physicalKey, keySymbol, __microcom_keyText, __microcom_alternateKeyText, info);
    }
    bool impl_RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        return RawTextInputEvent(timeStamp, text);
    }
    void impl_ScalingChanged (
        double scaling
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        ScalingChanged(scaling);
    }
    void impl_LostFocus () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        LostFocus();
    }
    IAvnAutomationPeer* impl_GetAutomationPeer () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        return GetAutomationPeer()._microcom_detach();
    }
    AvnDragDropEffects impl_DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        IAvnClipboard* clipboard,
        void* dataTransferHandle
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowBaseEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowBaseEvents*>(this), false);
        ComPtr<IAvnClipboard> __microcom_clipboard;
        __microcom_clipboard._microcom_attach(clipboard, false);
        return DragEvent(type, position, modifiers, effects, __microcom_clipboard, dataTransferHandle);
    }
};
template<>
struct MicroComImpl<IAvnWindowEvents> : public MicroComImplBase<IAvnWindowEvents>, public IAvnWindowEvents
{
    virtual bool Closing () = 0;
    virtual void WindowStateChanged (
        AvnWindowState state
    ) = 0;
    virtual void GotInputWhenDisabled () = 0;
    virtual void Activated () = 0;
    virtual void Deactivated () = 0;
    virtual void PositionChanged (
        AvnPoint position
    ) = 0;
    virtual void Closed () = 0;
    virtual HRESULT Paint () = 0;
    virtual void Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    ) = 0;
    virtual void RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    ) = 0;
    virtual bool RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        const ComPtr<IAvnString>& keyText,
        const ComPtr<IAvnString>& alternateKeyText,
        AvnKeyEventInfo info
    ) = 0;
    virtual bool RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    ) = 0;
    virtual void ScalingChanged (
        double scaling
    ) = 0;
    virtual void LostFocus () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetAutomationPeer () = 0;
    virtual AvnDragDropEffects DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        const ComPtr<IAvnClipboard>& clipboard,
        void* dataTransferHandle
    ) = 0;
    bool impl_Closing () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        return Closing();
    }
    void impl_WindowStateChanged (
        AvnWindowState state
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        WindowStateChanged(state);
    }
    void impl_GotInputWhenDisabled () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        GotInputWhenDisabled();
    }
    void impl_Activated () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        Activated();
    }
    void impl_Deactivated () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        Deactivated();
    }
    void impl_PositionChanged (
        AvnPoint position
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        PositionChanged(position);
    }
    void impl_Closed () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        Closed();
    }
    HRESULT impl_Paint () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        return Paint();
    }
    void impl_Resized (
        const AvnSize& size,
        AvnPlatformResizeReason reason
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        Resized(size, reason);
    }
    void impl_RawMouseEvent (
        AvnRawMouseEventType type,
        AvnPointerDeviceType deviceType,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnPoint point,
        AvnVector delta,
        float pressure,
        int pressureStage,
        float xTilt,
        float yTilt,
        AvnGesturePhase phase,
        AvnGesturePhase momentumPhase,
        AvnVector rawDelta,
        bool hasPreciseScrollingDeltas
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        RawMouseEvent(type, deviceType, timeStamp, modifiers, point, delta, pressure, pressureStage, xTilt, yTilt, phase, momentumPhase, rawDelta, hasPreciseScrollingDeltas);
    }
    bool impl_RawKeyEvent (
        AvnRawKeyEventType type,
        u_int64_t timeStamp,
        AvnInputModifiers modifiers,
        AvnKey key,
        AvnPhysicalKey physicalKey,
        const char* keySymbol,
        IAvnString* keyText,
        IAvnString* alternateKeyText,
        AvnKeyEventInfo info
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        ComPtr<IAvnString> __microcom_keyText;
        __microcom_keyText._microcom_attach(keyText, false);
        ComPtr<IAvnString> __microcom_alternateKeyText;
        __microcom_alternateKeyText._microcom_attach(alternateKeyText, false);
        return RawKeyEvent(type, timeStamp, modifiers, key, physicalKey, keySymbol, __microcom_keyText, __microcom_alternateKeyText, info);
    }
    bool impl_RawTextInputEvent (
        u_int64_t timeStamp,
        const char* text
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        return RawTextInputEvent(timeStamp, text);
    }
    void impl_ScalingChanged (
        double scaling
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        ScalingChanged(scaling);
    }
    void impl_LostFocus () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        LostFocus();
    }
    IAvnAutomationPeer* impl_GetAutomationPeer () final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        return GetAutomationPeer()._microcom_detach();
    }
    AvnDragDropEffects impl_DragEvent (
        AvnDragEventType type,
        AvnPoint position,
        AvnInputModifiers modifiers,
        AvnDragDropEffects effects,
        IAvnClipboard* clipboard,
        void* dataTransferHandle
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnWindowEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnWindowEvents*>(this), false);
        ComPtr<IAvnClipboard> __microcom_clipboard;
        __microcom_clipboard._microcom_attach(clipboard, false);
        return DragEvent(type, position, modifiers, effects, __microcom_clipboard, dataTransferHandle);
    }
};
template<>
struct MicroComImpl<IAvnTextInputMethodClient> : public MicroComImplBase<IAvnTextInputMethodClient>, public IAvnTextInputMethodClient
{
    virtual void SetPreeditText (
        char* preeditText
    ) = 0;
    virtual void SelectInSurroundingText (
        int start,
        int end
    ) = 0;
    void impl_SetPreeditText (
        char* preeditText
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTextInputMethodClient> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTextInputMethodClient*>(this), false);
        SetPreeditText(preeditText);
    }
    void impl_SelectInSurroundingText (
        int start,
        int end
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTextInputMethodClient> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTextInputMethodClient*>(this), false);
        SelectInSurroundingText(start, end);
    }
};
template<>
struct MicroComImpl<IAvnTextInputMethod> : public MicroComImplBase<IAvnTextInputMethod>, public IAvnTextInputMethod
{
    virtual HRESULT SetClient (
        const ComPtr<IAvnTextInputMethodClient>& client
    ) = 0;
    virtual void Reset () = 0;
    virtual void SetCursorRect (
        AvnRect rect
    ) = 0;
    virtual void SetSurroundingText (
        char* text,
        int start,
        int end
    ) = 0;
    virtual void SetSelectionInSurroundingText (
        int start,
        int end
    ) = 0;
    HRESULT impl_SetClient (
        IAvnTextInputMethodClient* client
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTextInputMethod> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTextInputMethod*>(this), false);
        ComPtr<IAvnTextInputMethodClient> __microcom_client;
        __microcom_client._microcom_attach(client, false);
        return SetClient(__microcom_client);
    }
    void impl_Reset () final
    {
        START_ARP_CALL;
        ComPtr<IAvnTextInputMethod> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTextInputMethod*>(this), false);
        Reset();
    }
    void impl_SetCursorRect (
        AvnRect rect
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTextInputMethod> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTextInputMethod*>(this), false);
        SetCursorRect(rect);
    }
    void impl_SetSurroundingText (
        char* text,
        int start,
        int end
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTextInputMethod> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTextInputMethod*>(this), false);
        SetSurroundingText(text, start, end);
    }
    void impl_SetSelectionInSurroundingText (
        int start,
        int end
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTextInputMethod> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTextInputMethod*>(this), false);
        SetSelectionInSurroundingText(start, end);
    }
};
template<>
struct MicroComImpl<IAvnMacOptions> : public MicroComImplBase<IAvnMacOptions>, public IAvnMacOptions
{
    virtual HRESULT SetShowInDock (
        int show
    ) = 0;
    virtual HRESULT SetApplicationTitle (
        char* utf8string
    ) = 0;
    virtual HRESULT SetDisableSetProcessName (
        int disable
    ) = 0;
    virtual HRESULT SetDisableAppDelegate (
        int disable
    ) = 0;
    HRESULT impl_SetShowInDock (
        int show
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMacOptions> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMacOptions*>(this), false);
        return SetShowInDock(show);
    }
    HRESULT impl_SetApplicationTitle (
        char* utf8string
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMacOptions> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMacOptions*>(this), false);
        return SetApplicationTitle(utf8string);
    }
    HRESULT impl_SetDisableSetProcessName (
        int disable
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMacOptions> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMacOptions*>(this), false);
        return SetDisableSetProcessName(disable);
    }
    HRESULT impl_SetDisableAppDelegate (
        int disable
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMacOptions> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMacOptions*>(this), false);
        return SetDisableAppDelegate(disable);
    }
};
template<>
struct MicroComImpl<IAvnActionCallback> : public MicroComImplBase<IAvnActionCallback>, public IAvnActionCallback
{
    virtual void Run () = 0;
    void impl_Run () final
    {
        START_ARP_CALL;
        ComPtr<IAvnActionCallback> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnActionCallback*>(this), false);
        Run();
    }
};
template<>
struct MicroComImpl<IAvnPlatformThreadingInterfaceEvents> : public MicroComImplBase<IAvnPlatformThreadingInterfaceEvents>, public IAvnPlatformThreadingInterfaceEvents
{
    virtual void Signaled () = 0;
    virtual void Timer () = 0;
    virtual void ReadyForBackgroundProcessing () = 0;
    void impl_Signaled () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterfaceEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterfaceEvents*>(this), false);
        Signaled();
    }
    void impl_Timer () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterfaceEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterfaceEvents*>(this), false);
        Timer();
    }
    void impl_ReadyForBackgroundProcessing () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterfaceEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterfaceEvents*>(this), false);
        ReadyForBackgroundProcessing();
    }
};
template<>
struct MicroComImpl<IAvnLoopCancellation> : public MicroComImplBase<IAvnLoopCancellation>, public IAvnLoopCancellation
{
    virtual void Cancel () = 0;
    void impl_Cancel () final
    {
        START_ARP_CALL;
        ComPtr<IAvnLoopCancellation> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnLoopCancellation*>(this), false);
        Cancel();
    }
};
template<>
struct MicroComImpl<IAvnPlatformThreadingInterface> : public MicroComImplBase<IAvnPlatformThreadingInterface>, public IAvnPlatformThreadingInterface
{
    virtual bool GetCurrentThreadIsLoopThread () = 0;
    virtual void SetEvents (
        const ComPtr<IAvnPlatformThreadingInterfaceEvents>& cb
    ) = 0;
    virtual ComPtr<IAvnLoopCancellation> CreateLoopCancellation () = 0;
    virtual void RunLoop (
        const ComPtr<IAvnLoopCancellation>& cancel
    ) = 0;
    virtual void Signal () = 0;
    virtual void UpdateTimer (
        int ms
    ) = 0;
    virtual void RequestBackgroundProcessing () = 0;
    bool impl_GetCurrentThreadIsLoopThread () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterface> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterface*>(this), false);
        return GetCurrentThreadIsLoopThread();
    }
    void impl_SetEvents (
        IAvnPlatformThreadingInterfaceEvents* cb
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterface> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterface*>(this), false);
        ComPtr<IAvnPlatformThreadingInterfaceEvents> __microcom_cb;
        __microcom_cb._microcom_attach(cb, false);
        SetEvents(__microcom_cb);
    }
    IAvnLoopCancellation* impl_CreateLoopCancellation () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterface> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterface*>(this), false);
        return CreateLoopCancellation()._microcom_detach();
    }
    void impl_RunLoop (
        IAvnLoopCancellation* cancel
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterface> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterface*>(this), false);
        ComPtr<IAvnLoopCancellation> __microcom_cancel;
        __microcom_cancel._microcom_attach(cancel, false);
        RunLoop(__microcom_cancel);
    }
    void impl_Signal () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterface> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterface*>(this), false);
        Signal();
    }
    void impl_UpdateTimer (
        int ms
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterface> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterface*>(this), false);
        UpdateTimer(ms);
    }
    void impl_RequestBackgroundProcessing () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformThreadingInterface> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformThreadingInterface*>(this), false);
        RequestBackgroundProcessing();
    }
};
template<>
struct MicroComImpl<IAvnSystemDialogEvents> : public MicroComImplBase<IAvnSystemDialogEvents>, public IAvnSystemDialogEvents
{
    virtual void OnCompleted (
        const ComPtr<IAvnStringArray>& array
    ) = 0;
    virtual void OnCompletedWithFilter (
        const ComPtr<IAvnStringArray>& array,
        int selectedFilterIndex
    ) = 0;
    void impl_OnCompleted (
        IAvnStringArray* array
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnSystemDialogEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnSystemDialogEvents*>(this), false);
        ComPtr<IAvnStringArray> __microcom_array;
        __microcom_array._microcom_attach(array, false);
        OnCompleted(__microcom_array);
    }
    void impl_OnCompletedWithFilter (
        IAvnStringArray* array,
        int selectedFilterIndex
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnSystemDialogEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnSystemDialogEvents*>(this), false);
        ComPtr<IAvnStringArray> __microcom_array;
        __microcom_array._microcom_attach(array, false);
        OnCompletedWithFilter(__microcom_array, selectedFilterIndex);
    }
};
template<>
struct MicroComImpl<IAvnStorageProvider> : public MicroComImplBase<IAvnStorageProvider>, public IAvnStorageProvider
{
    virtual void SelectFolderDialog (
        const ComPtr<IAvnTopLevel>& parentTopLevel,
        const ComPtr<IAvnSystemDialogEvents>& events,
        bool allowMultiple,
        const char* title,
        const char* initialPath
    ) = 0;
    virtual void OpenFileDialog (
        const ComPtr<IAvnTopLevel>& parentTopLevel,
        const ComPtr<IAvnSystemDialogEvents>& events,
        bool allowMultiple,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        const ComPtr<IAvnFilePickerFileTypes>& filters
    ) = 0;
    virtual void SaveFileDialog (
        const ComPtr<IAvnTopLevel>& parentTopLevel,
        const ComPtr<IAvnSystemDialogEvents>& events,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        const ComPtr<IAvnFilePickerFileTypes>& filters
    ) = 0;
    virtual HRESULT SaveBookmarkToBytes (
        const ComPtr<IAvnString>& fileUri,
        void** err,
        ComPtr<IAvnString>& ppv
    ) = 0;
    virtual HRESULT ReadBookmarkFromBytes (
        void* ptr,
        int len,
        ComPtr<IAvnString>& ppv
    ) = 0;
    virtual void ReleaseBookmark (
        const ComPtr<IAvnString>& fileUri
    ) = 0;
    virtual bool OpenSecurityScope (
        const ComPtr<IAvnString>& fileUri
    ) = 0;
    virtual void CloseSecurityScope (
        const ComPtr<IAvnString>& fileUri
    ) = 0;
    virtual HRESULT TryResolveFileReferenceUri (
        const ComPtr<IAvnString>& fileUri,
        ComPtr<IAvnString>& ret
    ) = 0;
    void impl_SelectFolderDialog (
        IAvnTopLevel* parentTopLevel,
        IAvnSystemDialogEvents* events,
        bool allowMultiple,
        const char* title,
        const char* initialPath
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnTopLevel> __microcom_parentTopLevel;
        __microcom_parentTopLevel._microcom_attach(parentTopLevel, false);
        ComPtr<IAvnSystemDialogEvents> __microcom_events;
        __microcom_events._microcom_attach(events, false);
        SelectFolderDialog(__microcom_parentTopLevel, __microcom_events, allowMultiple, title, initialPath);
    }
    void impl_OpenFileDialog (
        IAvnTopLevel* parentTopLevel,
        IAvnSystemDialogEvents* events,
        bool allowMultiple,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        IAvnFilePickerFileTypes* filters
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnTopLevel> __microcom_parentTopLevel;
        __microcom_parentTopLevel._microcom_attach(parentTopLevel, false);
        ComPtr<IAvnSystemDialogEvents> __microcom_events;
        __microcom_events._microcom_attach(events, false);
        ComPtr<IAvnFilePickerFileTypes> __microcom_filters;
        __microcom_filters._microcom_attach(filters, false);
        OpenFileDialog(__microcom_parentTopLevel, __microcom_events, allowMultiple, title, initialDirectory, initialFile, __microcom_filters);
    }
    void impl_SaveFileDialog (
        IAvnTopLevel* parentTopLevel,
        IAvnSystemDialogEvents* events,
        const char* title,
        const char* initialDirectory,
        const char* initialFile,
        IAvnFilePickerFileTypes* filters
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnTopLevel> __microcom_parentTopLevel;
        __microcom_parentTopLevel._microcom_attach(parentTopLevel, false);
        ComPtr<IAvnSystemDialogEvents> __microcom_events;
        __microcom_events._microcom_attach(events, false);
        ComPtr<IAvnFilePickerFileTypes> __microcom_filters;
        __microcom_filters._microcom_attach(filters, false);
        SaveFileDialog(__microcom_parentTopLevel, __microcom_events, title, initialDirectory, initialFile, __microcom_filters);
    }
    HRESULT impl_SaveBookmarkToBytes (
        IAvnString* fileUri,
        void** err,
        IAvnString** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnString> __microcom_fileUri;
        __microcom_fileUri._microcom_attach(fileUri, false);
        ComPtr<IAvnString> __microcom_ppv;
        auto __microcom_r = SaveBookmarkToBytes(__microcom_fileUri, err, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_ReadBookmarkFromBytes (
        void* ptr,
        int len,
        IAvnString** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnString> __microcom_ppv;
        auto __microcom_r = ReadBookmarkFromBytes(ptr, len, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    void impl_ReleaseBookmark (
        IAvnString* fileUri
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnString> __microcom_fileUri;
        __microcom_fileUri._microcom_attach(fileUri, false);
        ReleaseBookmark(__microcom_fileUri);
    }
    bool impl_OpenSecurityScope (
        IAvnString* fileUri
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnString> __microcom_fileUri;
        __microcom_fileUri._microcom_attach(fileUri, false);
        return OpenSecurityScope(__microcom_fileUri);
    }
    void impl_CloseSecurityScope (
        IAvnString* fileUri
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnString> __microcom_fileUri;
        __microcom_fileUri._microcom_attach(fileUri, false);
        CloseSecurityScope(__microcom_fileUri);
    }
    HRESULT impl_TryResolveFileReferenceUri (
        IAvnString* fileUri,
        IAvnString** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStorageProvider> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStorageProvider*>(this), false);
        ComPtr<IAvnString> __microcom_fileUri;
        __microcom_fileUri._microcom_attach(fileUri, false);
        ComPtr<IAvnString> __microcom_ret;
        auto __microcom_r = TryResolveFileReferenceUri(__microcom_fileUri, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnFilePickerFileTypes> : public MicroComImplBase<IAvnFilePickerFileTypes>, public IAvnFilePickerFileTypes
{
    virtual int GetCount () = 0;
    virtual bool IsDefaultType (
        int index
    ) = 0;
    virtual bool IsAnyType (
        int index
    ) = 0;
    virtual ComPtr<IAvnString> GetName (
        int index
    ) = 0;
    virtual HRESULT GetPatterns (
        int index,
        ComPtr<IAvnStringArray>& ppv
    ) = 0;
    virtual HRESULT GetExtensions (
        int index,
        ComPtr<IAvnStringArray>& ppv
    ) = 0;
    virtual HRESULT GetMimeTypes (
        int index,
        ComPtr<IAvnStringArray>& ppv
    ) = 0;
    virtual HRESULT GetAppleUniformTypeIdentifiers (
        int index,
        ComPtr<IAvnStringArray>& ppv
    ) = 0;
    int impl_GetCount () final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        return GetCount();
    }
    bool impl_IsDefaultType (
        int index
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        return IsDefaultType(index);
    }
    bool impl_IsAnyType (
        int index
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        return IsAnyType(index);
    }
    IAvnString* impl_GetName (
        int index
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        return GetName(index)._microcom_detach();
    }
    HRESULT impl_GetPatterns (
        int index,
        IAvnStringArray** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        ComPtr<IAvnStringArray> __microcom_ppv;
        auto __microcom_r = GetPatterns(index, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetExtensions (
        int index,
        IAvnStringArray** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        ComPtr<IAvnStringArray> __microcom_ppv;
        auto __microcom_r = GetExtensions(index, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetMimeTypes (
        int index,
        IAvnStringArray** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        ComPtr<IAvnStringArray> __microcom_ppv;
        auto __microcom_r = GetMimeTypes(index, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetAppleUniformTypeIdentifiers (
        int index,
        IAvnStringArray** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnFilePickerFileTypes> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnFilePickerFileTypes*>(this), false);
        ComPtr<IAvnStringArray> __microcom_ppv;
        auto __microcom_r = GetAppleUniformTypeIdentifiers(index, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnScreenEvents> : public MicroComImplBase<IAvnScreenEvents>, public IAvnScreenEvents
{
    virtual HRESULT OnChanged () = 0;
    HRESULT impl_OnChanged () final
    {
        START_ARP_CALL;
        ComPtr<IAvnScreenEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnScreenEvents*>(this), false);
        return OnChanged();
    }
};
template<>
struct MicroComImpl<IAvnScreens> : public MicroComImplBase<IAvnScreens>, public IAvnScreens
{
    virtual HRESULT GetScreenIds (
        unsigned int* ptrFirstResult,
        int* ret
    ) = 0;
    virtual HRESULT GetScreen (
        unsigned int screenId,
        void** localizedName,
        AvnScreen* ret
    ) = 0;
    HRESULT impl_GetScreenIds (
        unsigned int* ptrFirstResult,
        int* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnScreens> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnScreens*>(this), false);
        return GetScreenIds(ptrFirstResult, ret);
    }
    HRESULT impl_GetScreen (
        unsigned int screenId,
        void** localizedName,
        AvnScreen* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnScreens> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnScreens*>(this), false);
        return GetScreen(screenId, localizedName, ret);
    }
};
template<>
struct MicroComImpl<IAvnClipboard> : public MicroComImplBase<IAvnClipboard>, public IAvnClipboard
{
    virtual HRESULT GetFormats (
        int64_t changeCount,
        ComPtr<IAvnStringArray>& ret
    ) = 0;
    virtual HRESULT GetItemCount (
        int64_t changeCount,
        int* ret
    ) = 0;
    virtual HRESULT GetItemFormats (
        int index,
        int64_t changeCount,
        ComPtr<IAvnStringArray>& ret
    ) = 0;
    virtual HRESULT GetItemValueAsString (
        int index,
        int64_t changeCount,
        const char* format,
        ComPtr<IAvnString>& ret
    ) = 0;
    virtual HRESULT GetItemValueAsBytes (
        int index,
        int64_t changeCount,
        const char* format,
        ComPtr<IAvnString>& ret
    ) = 0;
    virtual HRESULT Clear (
        int64_t* ret
    ) = 0;
    virtual HRESULT GetChangeCount (
        int64_t* ret
    ) = 0;
    virtual HRESULT SetData (
        const ComPtr<IAvnClipboardDataSource>& dataSource
    ) = 0;
    virtual bool IsTextFormat (
        const char* format
    ) = 0;
    HRESULT impl_GetFormats (
        int64_t changeCount,
        IAvnStringArray** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        ComPtr<IAvnStringArray> __microcom_ret;
        auto __microcom_r = GetFormats(changeCount, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetItemCount (
        int64_t changeCount,
        int* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        return GetItemCount(changeCount, ret);
    }
    HRESULT impl_GetItemFormats (
        int index,
        int64_t changeCount,
        IAvnStringArray** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        ComPtr<IAvnStringArray> __microcom_ret;
        auto __microcom_r = GetItemFormats(index, changeCount, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetItemValueAsString (
        int index,
        int64_t changeCount,
        const char* format,
        IAvnString** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        ComPtr<IAvnString> __microcom_ret;
        auto __microcom_r = GetItemValueAsString(index, changeCount, format, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetItemValueAsBytes (
        int index,
        int64_t changeCount,
        const char* format,
        IAvnString** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        ComPtr<IAvnString> __microcom_ret;
        auto __microcom_r = GetItemValueAsBytes(index, changeCount, format, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_Clear (
        int64_t* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        return Clear(ret);
    }
    HRESULT impl_GetChangeCount (
        int64_t* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        return GetChangeCount(ret);
    }
    HRESULT impl_SetData (
        IAvnClipboardDataSource* dataSource
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        ComPtr<IAvnClipboardDataSource> __microcom_dataSource;
        __microcom_dataSource._microcom_attach(dataSource, false);
        return SetData(__microcom_dataSource);
    }
    bool impl_IsTextFormat (
        const char* format
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboard> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboard*>(this), false);
        return IsTextFormat(format);
    }
};
template<>
struct MicroComImpl<IAvnClipboardDataSource> : public MicroComImplBase<IAvnClipboardDataSource>, public IAvnClipboardDataSource
{
    virtual int GetItemCount () = 0;
    virtual HRESULT GetItem (
        int index,
        ComPtr<IAvnClipboardDataItem>& ppv
    ) = 0;
    int impl_GetItemCount () final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataSource> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataSource*>(this), false);
        return GetItemCount();
    }
    HRESULT impl_GetItem (
        int index,
        IAvnClipboardDataItem** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataSource> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataSource*>(this), false);
        ComPtr<IAvnClipboardDataItem> __microcom_ppv;
        auto __microcom_r = GetItem(index, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnClipboardDataItem> : public MicroComImplBase<IAvnClipboardDataItem>, public IAvnClipboardDataItem
{
    virtual HRESULT ProvideFormats (
        ComPtr<IAvnStringArray>& ppv
    ) = 0;
    virtual HRESULT GetValue (
        const char* format,
        ComPtr<IAvnClipboardDataValue>& ppv
    ) = 0;
    HRESULT impl_ProvideFormats (
        IAvnStringArray** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataItem*>(this), false);
        ComPtr<IAvnStringArray> __microcom_ppv;
        auto __microcom_r = ProvideFormats(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_GetValue (
        const char* format,
        IAvnClipboardDataValue** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataItem*>(this), false);
        ComPtr<IAvnClipboardDataValue> __microcom_ppv;
        auto __microcom_r = GetValue(format, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnClipboardDataValue> : public MicroComImplBase<IAvnClipboardDataValue>, public IAvnClipboardDataValue
{
    virtual bool IsString () = 0;
    virtual ComPtr<IAvnString> AsString () = 0;
    virtual long GetByteLength () = 0;
    virtual void CopyBytesTo (
        void* buffer
    ) = 0;
    bool impl_IsString () final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataValue> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataValue*>(this), false);
        return IsString();
    }
    IAvnString* impl_AsString () final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataValue> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataValue*>(this), false);
        return AsString()._microcom_detach();
    }
    long impl_GetByteLength () final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataValue> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataValue*>(this), false);
        return GetByteLength();
    }
    void impl_CopyBytesTo (
        void* buffer
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnClipboardDataValue> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnClipboardDataValue*>(this), false);
        CopyBytesTo(buffer);
    }
};
template<>
struct MicroComImpl<IAvnCursor> : public MicroComImplBase<IAvnCursor>, public IAvnCursor
{
};
template<>
struct MicroComImpl<IAvnCursorFactory> : public MicroComImplBase<IAvnCursorFactory>, public IAvnCursorFactory
{
    virtual HRESULT GetCursor (
        AvnStandardCursorType cursorType,
        ComPtr<IAvnCursor>& retOut
    ) = 0;
    virtual HRESULT CreateCustomCursor (
        void* bitmapData,
        size_t length,
        AvnPixelSize hotPixel,
        ComPtr<IAvnCursor>& retOut
    ) = 0;
    HRESULT impl_GetCursor (
        AvnStandardCursorType cursorType,
        IAvnCursor** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnCursorFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnCursorFactory*>(this), false);
        ComPtr<IAvnCursor> __microcom_retOut;
        auto __microcom_r = GetCursor(cursorType, __microcom_retOut);
        if (retOut) *retOut = __microcom_retOut._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_CreateCustomCursor (
        void* bitmapData,
        size_t length,
        AvnPixelSize hotPixel,
        IAvnCursor** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnCursorFactory> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnCursorFactory*>(this), false);
        ComPtr<IAvnCursor> __microcom_retOut;
        auto __microcom_r = CreateCustomCursor(bitmapData, length, hotPixel, __microcom_retOut);
        if (retOut) *retOut = __microcom_retOut._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnSoftwareRenderTarget> : public MicroComImplBase<IAvnSoftwareRenderTarget>, public IAvnSoftwareRenderTarget
{
    virtual HRESULT SetFrame (
        AvnFramebuffer* fb
    ) = 0;
    HRESULT impl_SetFrame (
        AvnFramebuffer* fb
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnSoftwareRenderTarget> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnSoftwareRenderTarget*>(this), false);
        return SetFrame(fb);
    }
};
template<>
struct MicroComImpl<IAvnGlDisplay> : public MicroComImplBase<IAvnGlDisplay>, public IAvnGlDisplay
{
    virtual HRESULT CreateContext (
        const ComPtr<IAvnGlContext>& share,
        ComPtr<IAvnGlContext>& ppv
    ) = 0;
    virtual void LegacyClearCurrentContext () = 0;
    virtual HRESULT WrapContext (
        void* native,
        ComPtr<IAvnGlContext>& ppv
    ) = 0;
    virtual void* GetProcAddress (
        char* proc
    ) = 0;
    HRESULT impl_CreateContext (
        IAvnGlContext* share,
        IAvnGlContext** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlDisplay> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlDisplay*>(this), false);
        ComPtr<IAvnGlContext> __microcom_share;
        __microcom_share._microcom_attach(share, false);
        ComPtr<IAvnGlContext> __microcom_ppv;
        auto __microcom_r = CreateContext(__microcom_share, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    void impl_LegacyClearCurrentContext () final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlDisplay> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlDisplay*>(this), false);
        LegacyClearCurrentContext();
    }
    HRESULT impl_WrapContext (
        void* native,
        IAvnGlContext** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlDisplay> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlDisplay*>(this), false);
        ComPtr<IAvnGlContext> __microcom_ppv;
        auto __microcom_r = WrapContext(native, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    void* impl_GetProcAddress (
        char* proc
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlDisplay> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlDisplay*>(this), false);
        return GetProcAddress(proc);
    }
};
template<>
struct MicroComImpl<IAvnGlContext> : public MicroComImplBase<IAvnGlContext>, public IAvnGlContext
{
    virtual HRESULT MakeCurrent (
        ComPtr<IUnknown>& ppv
    ) = 0;
    virtual HRESULT LegacyMakeCurrent () = 0;
    virtual int GetSampleCount () = 0;
    virtual int GetStencilSize () = 0;
    virtual void* GetNativeHandle () = 0;
    virtual int texImageIOSurface2D (
        int target,
        int internal_format,
        int width,
        int height,
        int format,
        int type,
        void* ioSurface,
        int plane
    ) = 0;
    virtual bool GetIOKitRegistryId (
        uint64_t* value
    ) = 0;
    HRESULT impl_MakeCurrent (
        IUnknown** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlContext> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlContext*>(this), false);
        ComPtr<IUnknown> __microcom_ppv;
        auto __microcom_r = MakeCurrent(__microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_LegacyMakeCurrent () final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlContext> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlContext*>(this), false);
        return LegacyMakeCurrent();
    }
    int impl_GetSampleCount () final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlContext> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlContext*>(this), false);
        return GetSampleCount();
    }
    int impl_GetStencilSize () final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlContext> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlContext*>(this), false);
        return GetStencilSize();
    }
    void* impl_GetNativeHandle () final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlContext> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlContext*>(this), false);
        return GetNativeHandle();
    }
    int impl_texImageIOSurface2D (
        int target,
        int internal_format,
        int width,
        int height,
        int format,
        int type,
        void* ioSurface,
        int plane
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlContext> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlContext*>(this), false);
        return texImageIOSurface2D(target, internal_format, width, height, format, type, ioSurface, plane);
    }
    bool impl_GetIOKitRegistryId (
        uint64_t* value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlContext> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlContext*>(this), false);
        return GetIOKitRegistryId(value);
    }
};
template<>
struct MicroComImpl<IAvnGlSurfaceRenderTarget> : public MicroComImplBase<IAvnGlSurfaceRenderTarget>, public IAvnGlSurfaceRenderTarget
{
    virtual HRESULT BeginDrawing (
        ComPtr<IAvnGlSurfaceRenderingSession>& ret
    ) = 0;
    HRESULT impl_BeginDrawing (
        IAvnGlSurfaceRenderingSession** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlSurfaceRenderTarget> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlSurfaceRenderTarget*>(this), false);
        ComPtr<IAvnGlSurfaceRenderingSession> __microcom_ret;
        auto __microcom_r = BeginDrawing(__microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnGlSurfaceRenderingSession> : public MicroComImplBase<IAvnGlSurfaceRenderingSession>, public IAvnGlSurfaceRenderingSession
{
    virtual HRESULT GetPixelSize (
        AvnPixelSize* ret
    ) = 0;
    virtual HRESULT GetScaling (
        double* ret
    ) = 0;
    HRESULT impl_GetPixelSize (
        AvnPixelSize* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlSurfaceRenderingSession> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlSurfaceRenderingSession*>(this), false);
        return GetPixelSize(ret);
    }
    HRESULT impl_GetScaling (
        double* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGlSurfaceRenderingSession> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGlSurfaceRenderingSession*>(this), false);
        return GetScaling(ret);
    }
};
template<>
struct MicroComImpl<IAvnMetalDisplay> : public MicroComImplBase<IAvnMetalDisplay>, public IAvnMetalDisplay
{
    virtual HRESULT CreateDevice (
        ComPtr<IAvnMetalDevice>& ret
    ) = 0;
    HRESULT impl_CreateDevice (
        IAvnMetalDevice** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDisplay> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDisplay*>(this), false);
        ComPtr<IAvnMetalDevice> __microcom_ret;
        auto __microcom_r = CreateDevice(__microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnMetalDevice> : public MicroComImplBase<IAvnMetalDevice>, public IAvnMetalDevice
{
    virtual void* GetDevice () = 0;
    virtual void* GetQueue () = 0;
    virtual bool GetIOKitRegistryId (
        uint64_t* value
    ) = 0;
    virtual HRESULT ImportIOSurface (
        void* handle,
        AvnPixelFormat pixelFormat,
        ComPtr<IAvnMetalTexture>& ppv
    ) = 0;
    virtual HRESULT ImportSharedEvent (
        void* mtlSharedEventInstance,
        ComPtr<IAvnMTLSharedEvent>& ppv
    ) = 0;
    virtual HRESULT SubmitWait (
        const ComPtr<IAvnMTLSharedEvent>& ev,
        uint64_t value
    ) = 0;
    virtual HRESULT SubmitSignal (
        const ComPtr<IAvnMTLSharedEvent>& ev,
        uint64_t value
    ) = 0;
    void* impl_GetDevice () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDevice> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDevice*>(this), false);
        return GetDevice();
    }
    void* impl_GetQueue () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDevice> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDevice*>(this), false);
        return GetQueue();
    }
    bool impl_GetIOKitRegistryId (
        uint64_t* value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDevice> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDevice*>(this), false);
        return GetIOKitRegistryId(value);
    }
    HRESULT impl_ImportIOSurface (
        void* handle,
        AvnPixelFormat pixelFormat,
        IAvnMetalTexture** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDevice> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDevice*>(this), false);
        ComPtr<IAvnMetalTexture> __microcom_ppv;
        auto __microcom_r = ImportIOSurface(handle, pixelFormat, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_ImportSharedEvent (
        void* mtlSharedEventInstance,
        IAvnMTLSharedEvent** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDevice> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDevice*>(this), false);
        ComPtr<IAvnMTLSharedEvent> __microcom_ppv;
        auto __microcom_r = ImportSharedEvent(mtlSharedEventInstance, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
    HRESULT impl_SubmitWait (
        IAvnMTLSharedEvent* ev,
        uint64_t value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDevice> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDevice*>(this), false);
        ComPtr<IAvnMTLSharedEvent> __microcom_ev;
        __microcom_ev._microcom_attach(ev, false);
        return SubmitWait(__microcom_ev, value);
    }
    HRESULT impl_SubmitSignal (
        IAvnMTLSharedEvent* ev,
        uint64_t value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalDevice> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalDevice*>(this), false);
        ComPtr<IAvnMTLSharedEvent> __microcom_ev;
        __microcom_ev._microcom_attach(ev, false);
        return SubmitSignal(__microcom_ev, value);
    }
};
template<>
struct MicroComImpl<IAvnMetalRenderTarget> : public MicroComImplBase<IAvnMetalRenderTarget>, public IAvnMetalRenderTarget
{
    virtual HRESULT BeginDrawing (
        AvnPixelSize size,
        double scaling,
        ComPtr<IAvnMetalRenderingSession>& ret
    ) = 0;
    virtual bool IsReady () = 0;
    HRESULT impl_BeginDrawing (
        AvnPixelSize size,
        double scaling,
        IAvnMetalRenderingSession** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalRenderTarget> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalRenderTarget*>(this), false);
        ComPtr<IAvnMetalRenderingSession> __microcom_ret;
        auto __microcom_r = BeginDrawing(size, scaling, __microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    bool impl_IsReady () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalRenderTarget> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalRenderTarget*>(this), false);
        return IsReady();
    }
};
template<>
struct MicroComImpl<IAvnMTLSharedEvent> : public MicroComImplBase<IAvnMTLSharedEvent>, public IAvnMTLSharedEvent
{
    virtual void* GetNativeHandle () = 0;
    virtual bool Wait (
        uint64_t value,
        uint64_t timeoutMS
    ) = 0;
    virtual void SetSignaledValue (
        uint64_t value
    ) = 0;
    virtual uint64_t GetSignaledValue () = 0;
    void* impl_GetNativeHandle () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMTLSharedEvent> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMTLSharedEvent*>(this), false);
        return GetNativeHandle();
    }
    bool impl_Wait (
        uint64_t value,
        uint64_t timeoutMS
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMTLSharedEvent> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMTLSharedEvent*>(this), false);
        return Wait(value, timeoutMS);
    }
    void impl_SetSignaledValue (
        uint64_t value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMTLSharedEvent> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMTLSharedEvent*>(this), false);
        SetSignaledValue(value);
    }
    uint64_t impl_GetSignaledValue () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMTLSharedEvent> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMTLSharedEvent*>(this), false);
        return GetSignaledValue();
    }
};
template<>
struct MicroComImpl<IAvnMetalTexture> : public MicroComImplBase<IAvnMetalTexture>, public IAvnMetalTexture
{
    virtual void* GetNativeHandle () = 0;
    virtual int GetWidth () = 0;
    virtual int GetHeight () = 0;
    virtual int GetSampleCount () = 0;
    void* impl_GetNativeHandle () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalTexture> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalTexture*>(this), false);
        return GetNativeHandle();
    }
    int impl_GetWidth () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalTexture> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalTexture*>(this), false);
        return GetWidth();
    }
    int impl_GetHeight () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalTexture> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalTexture*>(this), false);
        return GetHeight();
    }
    int impl_GetSampleCount () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalTexture> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalTexture*>(this), false);
        return GetSampleCount();
    }
};
template<>
struct MicroComImpl<IAvnNativeObjectsMemoryManagement> : public MicroComImplBase<IAvnNativeObjectsMemoryManagement>, public IAvnNativeObjectsMemoryManagement
{
    virtual void RetainNSObject (
        void* obj
    ) = 0;
    virtual void ReleaseNSObject (
        void* obj
    ) = 0;
    virtual uint64_t GetRetainCountForNSObject (
        void* obj
    ) = 0;
    virtual void RetainCFObject (
        void* obj
    ) = 0;
    virtual void ReleaseCFObject (
        void* obj
    ) = 0;
    virtual int64_t GetRetainCountForCFObject (
        void* obj
    ) = 0;
    void impl_RetainNSObject (
        void* obj
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeObjectsMemoryManagement> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeObjectsMemoryManagement*>(this), false);
        RetainNSObject(obj);
    }
    void impl_ReleaseNSObject (
        void* obj
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeObjectsMemoryManagement> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeObjectsMemoryManagement*>(this), false);
        ReleaseNSObject(obj);
    }
    uint64_t impl_GetRetainCountForNSObject (
        void* obj
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeObjectsMemoryManagement> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeObjectsMemoryManagement*>(this), false);
        return GetRetainCountForNSObject(obj);
    }
    void impl_RetainCFObject (
        void* obj
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeObjectsMemoryManagement> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeObjectsMemoryManagement*>(this), false);
        RetainCFObject(obj);
    }
    void impl_ReleaseCFObject (
        void* obj
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeObjectsMemoryManagement> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeObjectsMemoryManagement*>(this), false);
        ReleaseCFObject(obj);
    }
    int64_t impl_GetRetainCountForCFObject (
        void* obj
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeObjectsMemoryManagement> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeObjectsMemoryManagement*>(this), false);
        return GetRetainCountForCFObject(obj);
    }
};
template<>
struct MicroComImpl<IAvnMetalRenderingSession> : public MicroComImplBase<IAvnMetalRenderingSession>, public IAvnMetalRenderingSession
{
    virtual HRESULT GetPixelSize (
        AvnPixelSize* ret
    ) = 0;
    virtual double GetScaling () = 0;
    virtual void* GetTexture () = 0;
    HRESULT impl_GetPixelSize (
        AvnPixelSize* ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalRenderingSession> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalRenderingSession*>(this), false);
        return GetPixelSize(ret);
    }
    double impl_GetScaling () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalRenderingSession> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalRenderingSession*>(this), false);
        return GetScaling();
    }
    void* impl_GetTexture () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMetalRenderingSession> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMetalRenderingSession*>(this), false);
        return GetTexture();
    }
};
template<>
struct MicroComImpl<IAvnTrayIcon> : public MicroComImplBase<IAvnTrayIcon>, public IAvnTrayIcon
{
    virtual HRESULT SetIcon (
        void* data,
        size_t length
    ) = 0;
    virtual HRESULT SetMenu (
        const ComPtr<IAvnMenu>& menu
    ) = 0;
    virtual HRESULT SetIsVisible (
        bool isVisible
    ) = 0;
    virtual HRESULT SetToolTipText (
        char* text
    ) = 0;
    virtual HRESULT SetIsTemplateIcon (
        bool text
    ) = 0;
    HRESULT impl_SetIcon (
        void* data,
        size_t length
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTrayIcon> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTrayIcon*>(this), false);
        return SetIcon(data, length);
    }
    HRESULT impl_SetMenu (
        IAvnMenu* menu
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTrayIcon> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTrayIcon*>(this), false);
        ComPtr<IAvnMenu> __microcom_menu;
        __microcom_menu._microcom_attach(menu, false);
        return SetMenu(__microcom_menu);
    }
    HRESULT impl_SetIsVisible (
        bool isVisible
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTrayIcon> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTrayIcon*>(this), false);
        return SetIsVisible(isVisible);
    }
    HRESULT impl_SetToolTipText (
        char* text
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTrayIcon> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTrayIcon*>(this), false);
        return SetToolTipText(text);
    }
    HRESULT impl_SetIsTemplateIcon (
        bool text
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnTrayIcon> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnTrayIcon*>(this), false);
        return SetIsTemplateIcon(text);
    }
};
template<>
struct MicroComImpl<IAvnMenu> : public MicroComImplBase<IAvnMenu>, public IAvnMenu
{
    virtual HRESULT InsertItem (
        int index,
        const ComPtr<IAvnMenuItem>& item
    ) = 0;
    virtual HRESULT RemoveItem (
        const ComPtr<IAvnMenuItem>& item
    ) = 0;
    virtual HRESULT SetTitle (
        char* utf8String
    ) = 0;
    virtual HRESULT Clear () = 0;
    HRESULT impl_InsertItem (
        int index,
        IAvnMenuItem* item
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenu> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenu*>(this), false);
        ComPtr<IAvnMenuItem> __microcom_item;
        __microcom_item._microcom_attach(item, false);
        return InsertItem(index, __microcom_item);
    }
    HRESULT impl_RemoveItem (
        IAvnMenuItem* item
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenu> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenu*>(this), false);
        ComPtr<IAvnMenuItem> __microcom_item;
        __microcom_item._microcom_attach(item, false);
        return RemoveItem(__microcom_item);
    }
    HRESULT impl_SetTitle (
        char* utf8String
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenu> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenu*>(this), false);
        return SetTitle(utf8String);
    }
    HRESULT impl_Clear () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenu> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenu*>(this), false);
        return Clear();
    }
};
template<>
struct MicroComImpl<IAvnPredicateCallback> : public MicroComImplBase<IAvnPredicateCallback>, public IAvnPredicateCallback
{
    virtual bool Evaluate () = 0;
    bool impl_Evaluate () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPredicateCallback> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPredicateCallback*>(this), false);
        return Evaluate();
    }
};
template<>
struct MicroComImpl<IAvnMenuItem> : public MicroComImplBase<IAvnMenuItem>, public IAvnMenuItem
{
    virtual HRESULT SetSubMenu (
        const ComPtr<IAvnMenu>& menu
    ) = 0;
    virtual HRESULT SetTitle (
        char* utf8String
    ) = 0;
    virtual HRESULT SetToolTip (
        char* utf8String
    ) = 0;
    virtual HRESULT SetGesture (
        AvnKey key,
        AvnInputModifiers modifiers
    ) = 0;
    virtual HRESULT SetAction (
        const ComPtr<IAvnPredicateCallback>& predicate,
        const ComPtr<IAvnActionCallback>& callback
    ) = 0;
    virtual HRESULT SetIsChecked (
        bool isChecked
    ) = 0;
    virtual HRESULT SetIsVisible (
        bool isVisible
    ) = 0;
    virtual HRESULT SetToggleType (
        AvnMenuItemToggleType toggleType
    ) = 0;
    virtual HRESULT SetIcon (
        void* data,
        size_t length
    ) = 0;
    HRESULT impl_SetSubMenu (
        IAvnMenu* menu
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        ComPtr<IAvnMenu> __microcom_menu;
        __microcom_menu._microcom_attach(menu, false);
        return SetSubMenu(__microcom_menu);
    }
    HRESULT impl_SetTitle (
        char* utf8String
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        return SetTitle(utf8String);
    }
    HRESULT impl_SetToolTip (
        char* utf8String
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        return SetToolTip(utf8String);
    }
    HRESULT impl_SetGesture (
        AvnKey key,
        AvnInputModifiers modifiers
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        return SetGesture(key, modifiers);
    }
    HRESULT impl_SetAction (
        IAvnPredicateCallback* predicate,
        IAvnActionCallback* callback
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        ComPtr<IAvnPredicateCallback> __microcom_predicate;
        __microcom_predicate._microcom_attach(predicate, false);
        ComPtr<IAvnActionCallback> __microcom_callback;
        __microcom_callback._microcom_attach(callback, false);
        return SetAction(__microcom_predicate, __microcom_callback);
    }
    HRESULT impl_SetIsChecked (
        bool isChecked
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        return SetIsChecked(isChecked);
    }
    HRESULT impl_SetIsVisible (
        bool isVisible
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        return SetIsVisible(isVisible);
    }
    HRESULT impl_SetToggleType (
        AvnMenuItemToggleType toggleType
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        return SetToggleType(toggleType);
    }
    HRESULT impl_SetIcon (
        void* data,
        size_t length
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuItem> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuItem*>(this), false);
        return SetIcon(data, length);
    }
};
template<>
struct MicroComImpl<IAvnMenuEvents> : public MicroComImplBase<IAvnMenuEvents>, public IAvnMenuEvents
{
    virtual void NeedsUpdate () = 0;
    virtual void Opening () = 0;
    virtual void Closed () = 0;
    void impl_NeedsUpdate () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuEvents*>(this), false);
        NeedsUpdate();
    }
    void impl_Opening () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuEvents*>(this), false);
        Opening();
    }
    void impl_Closed () final
    {
        START_ARP_CALL;
        ComPtr<IAvnMenuEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnMenuEvents*>(this), false);
        Closed();
    }
};
template<>
struct MicroComImpl<IAvnStringArray> : public MicroComImplBase<IAvnStringArray>, public IAvnStringArray
{
    virtual unsigned int GetCount () = 0;
    virtual HRESULT Get (
        unsigned int index,
        ComPtr<IAvnString>& ppv
    ) = 0;
    unsigned int impl_GetCount () final
    {
        START_ARP_CALL;
        ComPtr<IAvnStringArray> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStringArray*>(this), false);
        return GetCount();
    }
    HRESULT impl_Get (
        unsigned int index,
        IAvnString** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnStringArray> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnStringArray*>(this), false);
        ComPtr<IAvnString> __microcom_ppv;
        auto __microcom_r = Get(index, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnDndResultCallback> : public MicroComImplBase<IAvnDndResultCallback>, public IAvnDndResultCallback
{
    virtual void OnDragAndDropComplete (
        AvnDragDropEffects effecct
    ) = 0;
    void impl_OnDragAndDropComplete (
        AvnDragDropEffects effecct
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnDndResultCallback> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnDndResultCallback*>(this), false);
        OnDragAndDropComplete(effecct);
    }
};
template<>
struct MicroComImpl<IAvnGCHandleDeallocatorCallback> : public MicroComImplBase<IAvnGCHandleDeallocatorCallback>, public IAvnGCHandleDeallocatorCallback
{
    virtual void FreeGCHandle (
        void* handle
    ) = 0;
    void impl_FreeGCHandle (
        void* handle
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnGCHandleDeallocatorCallback> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnGCHandleDeallocatorCallback*>(this), false);
        FreeGCHandle(handle);
    }
};
template<>
struct MicroComImpl<IAvnDispatcher> : public MicroComImplBase<IAvnDispatcher>, public IAvnDispatcher
{
    virtual void Post (
        const ComPtr<IAvnActionCallback>& cb
    ) = 0;
    void impl_Post (
        IAvnActionCallback* cb
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnDispatcher> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnDispatcher*>(this), false);
        ComPtr<IAvnActionCallback> __microcom_cb;
        __microcom_cb._microcom_attach(cb, false);
        Post(__microcom_cb);
    }
};
template<>
struct MicroComImpl<IAvnNativeControlHost> : public MicroComImplBase<IAvnNativeControlHost>, public IAvnNativeControlHost
{
    virtual HRESULT CreateDefaultChild (
        void* parent,
        void** retOut
    ) = 0;
    virtual ComPtr<IAvnNativeControlHostTopLevelAttachment> CreateAttachment () = 0;
    virtual void DestroyDefaultChild (
        void* child
    ) = 0;
    HRESULT impl_CreateDefaultChild (
        void* parent,
        void** retOut
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHost> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHost*>(this), false);
        return CreateDefaultChild(parent, retOut);
    }
    IAvnNativeControlHostTopLevelAttachment* impl_CreateAttachment () final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHost> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHost*>(this), false);
        return CreateAttachment()._microcom_detach();
    }
    void impl_DestroyDefaultChild (
        void* child
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHost> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHost*>(this), false);
        DestroyDefaultChild(child);
    }
};
template<>
struct MicroComImpl<IAvnNativeControlHostTopLevelAttachment> : public MicroComImplBase<IAvnNativeControlHostTopLevelAttachment>, public IAvnNativeControlHostTopLevelAttachment
{
    virtual void* GetParentHandle () = 0;
    virtual HRESULT InitializeWithChildHandle (
        void* child
    ) = 0;
    virtual HRESULT AttachTo (
        const ComPtr<IAvnNativeControlHost>& host
    ) = 0;
    virtual void ShowInBounds (
        float x,
        float y,
        float width,
        float height
    ) = 0;
    virtual void HideWithSize (
        float width,
        float height
    ) = 0;
    virtual void ReleaseChild () = 0;
    void* impl_GetParentHandle () final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHostTopLevelAttachment> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHostTopLevelAttachment*>(this), false);
        return GetParentHandle();
    }
    HRESULT impl_InitializeWithChildHandle (
        void* child
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHostTopLevelAttachment> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHostTopLevelAttachment*>(this), false);
        return InitializeWithChildHandle(child);
    }
    HRESULT impl_AttachTo (
        IAvnNativeControlHost* host
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHostTopLevelAttachment> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHostTopLevelAttachment*>(this), false);
        ComPtr<IAvnNativeControlHost> __microcom_host;
        __microcom_host._microcom_attach(host, false);
        return AttachTo(__microcom_host);
    }
    void impl_ShowInBounds (
        float x,
        float y,
        float width,
        float height
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHostTopLevelAttachment> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHostTopLevelAttachment*>(this), false);
        ShowInBounds(x, y, width, height);
    }
    void impl_HideWithSize (
        float width,
        float height
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHostTopLevelAttachment> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHostTopLevelAttachment*>(this), false);
        HideWithSize(width, height);
    }
    void impl_ReleaseChild () final
    {
        START_ARP_CALL;
        ComPtr<IAvnNativeControlHostTopLevelAttachment> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnNativeControlHostTopLevelAttachment*>(this), false);
        ReleaseChild();
    }
};
template<>
struct MicroComImpl<IAvnApplicationEvents> : public MicroComImplBase<IAvnApplicationEvents>, public IAvnApplicationEvents
{
    virtual void FilesOpened (
        const ComPtr<IAvnStringArray>& args
    ) = 0;
    virtual void UrlsOpened (
        const ComPtr<IAvnStringArray>& urls
    ) = 0;
    virtual AvnShutdownReply TryShutdown (
        bool isOSShutdown
    ) = 0;
    virtual void OnReopen () = 0;
    virtual void OnHide () = 0;
    virtual void OnUnhide () = 0;
    virtual void OnActivate () = 0;
    virtual void OnDeactivate () = 0;
    virtual void OnTerminating () = 0;
    void impl_FilesOpened (
        IAvnStringArray* args
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        ComPtr<IAvnStringArray> __microcom_args;
        __microcom_args._microcom_attach(args, false);
        FilesOpened(__microcom_args);
    }
    void impl_UrlsOpened (
        IAvnStringArray* urls
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        ComPtr<IAvnStringArray> __microcom_urls;
        __microcom_urls._microcom_attach(urls, false);
        UrlsOpened(__microcom_urls);
    }
    AvnShutdownReply impl_TryShutdown (
        bool isOSShutdown
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        return TryShutdown(isOSShutdown);
    }
    void impl_OnReopen () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        OnReopen();
    }
    void impl_OnHide () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        OnHide();
    }
    void impl_OnUnhide () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        OnUnhide();
    }
    void impl_OnActivate () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        OnActivate();
    }
    void impl_OnDeactivate () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        OnDeactivate();
    }
    void impl_OnTerminating () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationEvents> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationEvents*>(this), false);
        OnTerminating();
    }
};
template<>
struct MicroComImpl<IAvnApplicationCommands> : public MicroComImplBase<IAvnApplicationCommands>, public IAvnApplicationCommands
{
    virtual HRESULT UnhideApp () = 0;
    virtual HRESULT HideApp () = 0;
    virtual HRESULT ShowAll () = 0;
    virtual HRESULT HideOthers () = 0;
    HRESULT impl_UnhideApp () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationCommands> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationCommands*>(this), false);
        return UnhideApp();
    }
    HRESULT impl_HideApp () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationCommands> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationCommands*>(this), false);
        return HideApp();
    }
    HRESULT impl_ShowAll () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationCommands> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationCommands*>(this), false);
        return ShowAll();
    }
    HRESULT impl_HideOthers () final
    {
        START_ARP_CALL;
        ComPtr<IAvnApplicationCommands> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnApplicationCommands*>(this), false);
        return HideOthers();
    }
};
template<>
struct MicroComImpl<IAvnAutomationPeer> : public MicroComImplBase<IAvnAutomationPeer>, public IAvnAutomationPeer
{
    virtual ComPtr<IAvnAutomationNode> GetNode () = 0;
    virtual void SetNode (
        const ComPtr<IAvnAutomationNode>& node
    ) = 0;
    virtual ComPtr<IAvnString> GetAcceleratorKey () = 0;
    virtual ComPtr<IAvnString> GetAccessKey () = 0;
    virtual AvnAutomationControlType GetAutomationControlType () = 0;
    virtual ComPtr<IAvnString> GetAutomationId () = 0;
    virtual AvnRect GetBoundingRectangle () = 0;
    virtual ComPtr<IAvnAutomationPeerArray> GetChildren () = 0;
    virtual ComPtr<IAvnString> GetClassName () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetLabeledBy () = 0;
    virtual ComPtr<IAvnString> GetName () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetParent () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetTemplatedParent () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetVisualRoot () = 0;
    virtual bool HasKeyboardFocus () = 0;
    virtual bool IsContentElement () = 0;
    virtual bool IsControlElement () = 0;
    virtual bool IsEnabled () = 0;
    virtual bool IsKeyboardFocusable () = 0;
    virtual void SetFocus () = 0;
    virtual bool ShowContextMenu () = 0;
    virtual bool HasContextMenu () = 0;
    virtual void BringIntoView () = 0;
    virtual ComPtr<IAvnAutomationPeer> GetRootPeer () = 0;
    virtual bool IsInteropPeer () = 0;
    virtual void* InteropPeer_GetNativeControlHandle () = 0;
    virtual bool IsRootProvider () = 0;
    virtual ComPtr<IAvnWindowBase> RootProvider_GetWindow () = 0;
    virtual ComPtr<IAvnAutomationPeer> RootProvider_GetFocus () = 0;
    virtual ComPtr<IAvnAutomationPeer> RootProvider_GetPeerFromPoint (
        AvnPoint point
    ) = 0;
    virtual bool IsEmbeddedRootProvider () = 0;
    virtual ComPtr<IAvnAutomationPeer> EmbeddedRootProvider_GetFocus () = 0;
    virtual ComPtr<IAvnAutomationPeer> EmbeddedRootProvider_GetPeerFromPoint (
        AvnPoint point
    ) = 0;
    virtual bool IsExpandCollapseProvider () = 0;
    virtual bool ExpandCollapseProvider_GetIsExpanded () = 0;
    virtual bool ExpandCollapseProvider_GetShowsMenu () = 0;
    virtual void ExpandCollapseProvider_Expand () = 0;
    virtual void ExpandCollapseProvider_Collapse () = 0;
    virtual bool IsInvokeProvider () = 0;
    virtual void InvokeProvider_Invoke () = 0;
    virtual bool IsRangeValueProvider () = 0;
    virtual double RangeValueProvider_GetValue () = 0;
    virtual double RangeValueProvider_GetMinimum () = 0;
    virtual double RangeValueProvider_GetMaximum () = 0;
    virtual double RangeValueProvider_GetSmallChange () = 0;
    virtual double RangeValueProvider_GetLargeChange () = 0;
    virtual void RangeValueProvider_SetValue (
        double value
    ) = 0;
    virtual bool RangeValueProvider_IsReadOnly () = 0;
    virtual bool IsSelectionItemProvider () = 0;
    virtual bool SelectionItemProvider_IsSelected () = 0;
    virtual void SelectionItemProvider_Select () = 0;
    virtual void SelectionItemProvider_AddToSelection () = 0;
    virtual void SelectionItemProvider_RemoveFromSelection () = 0;
    virtual ComPtr<IAvnAutomationPeer> SelectionItemProvider_GetSelectionContainer () = 0;
    virtual ComPtr<IAvnAutomationPeer> ScrollProvider_GetHorizontalScrollBar () = 0;
    virtual ComPtr<IAvnAutomationPeer> ScrollProvider_GetVerticalScrollBar () = 0;
    virtual bool IsToggleProvider () = 0;
    virtual int ToggleProvider_GetToggleState () = 0;
    virtual void ToggleProvider_Toggle () = 0;
    virtual bool IsValueProvider () = 0;
    virtual ComPtr<IAvnString> ValueProvider_GetValue () = 0;
    virtual void ValueProvider_SetValue (
        const char* value
    ) = 0;
    virtual bool ValueProvider_IsReadOnly () = 0;
    virtual ComPtr<IAvnString> GetHelpText () = 0;
    virtual ComPtr<IAvnString> GetPlaceholderText () = 0;
    virtual AvnLandmarkType GetLandmarkType () = 0;
    virtual int GetHeadingLevel () = 0;
    virtual bool IsPassword () = 0;
    virtual AvnLiveSetting GetLiveSetting () = 0;
    IAvnAutomationNode* impl_GetNode () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetNode()._microcom_detach();
    }
    void impl_SetNode (
        IAvnAutomationNode* node
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        ComPtr<IAvnAutomationNode> __microcom_node;
        __microcom_node._microcom_attach(node, false);
        SetNode(__microcom_node);
    }
    IAvnString* impl_GetAcceleratorKey () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetAcceleratorKey()._microcom_detach();
    }
    IAvnString* impl_GetAccessKey () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetAccessKey()._microcom_detach();
    }
    AvnAutomationControlType impl_GetAutomationControlType () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetAutomationControlType();
    }
    IAvnString* impl_GetAutomationId () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetAutomationId()._microcom_detach();
    }
    AvnRect impl_GetBoundingRectangle () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetBoundingRectangle();
    }
    IAvnAutomationPeerArray* impl_GetChildren () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetChildren()._microcom_detach();
    }
    IAvnString* impl_GetClassName () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetClassName()._microcom_detach();
    }
    IAvnAutomationPeer* impl_GetLabeledBy () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetLabeledBy()._microcom_detach();
    }
    IAvnString* impl_GetName () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetName()._microcom_detach();
    }
    IAvnAutomationPeer* impl_GetParent () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetParent()._microcom_detach();
    }
    IAvnAutomationPeer* impl_GetTemplatedParent () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetTemplatedParent()._microcom_detach();
    }
    IAvnAutomationPeer* impl_GetVisualRoot () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetVisualRoot()._microcom_detach();
    }
    bool impl_HasKeyboardFocus () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return HasKeyboardFocus();
    }
    bool impl_IsContentElement () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsContentElement();
    }
    bool impl_IsControlElement () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsControlElement();
    }
    bool impl_IsEnabled () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsEnabled();
    }
    bool impl_IsKeyboardFocusable () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsKeyboardFocusable();
    }
    void impl_SetFocus () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        SetFocus();
    }
    bool impl_ShowContextMenu () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ShowContextMenu();
    }
    bool impl_HasContextMenu () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return HasContextMenu();
    }
    void impl_BringIntoView () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        BringIntoView();
    }
    IAvnAutomationPeer* impl_GetRootPeer () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetRootPeer()._microcom_detach();
    }
    bool impl_IsInteropPeer () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsInteropPeer();
    }
    void* impl_InteropPeer_GetNativeControlHandle () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return InteropPeer_GetNativeControlHandle();
    }
    bool impl_IsRootProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsRootProvider();
    }
    IAvnWindowBase* impl_RootProvider_GetWindow () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RootProvider_GetWindow()._microcom_detach();
    }
    IAvnAutomationPeer* impl_RootProvider_GetFocus () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RootProvider_GetFocus()._microcom_detach();
    }
    IAvnAutomationPeer* impl_RootProvider_GetPeerFromPoint (
        AvnPoint point
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RootProvider_GetPeerFromPoint(point)._microcom_detach();
    }
    bool impl_IsEmbeddedRootProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsEmbeddedRootProvider();
    }
    IAvnAutomationPeer* impl_EmbeddedRootProvider_GetFocus () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return EmbeddedRootProvider_GetFocus()._microcom_detach();
    }
    IAvnAutomationPeer* impl_EmbeddedRootProvider_GetPeerFromPoint (
        AvnPoint point
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return EmbeddedRootProvider_GetPeerFromPoint(point)._microcom_detach();
    }
    bool impl_IsExpandCollapseProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsExpandCollapseProvider();
    }
    bool impl_ExpandCollapseProvider_GetIsExpanded () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ExpandCollapseProvider_GetIsExpanded();
    }
    bool impl_ExpandCollapseProvider_GetShowsMenu () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ExpandCollapseProvider_GetShowsMenu();
    }
    void impl_ExpandCollapseProvider_Expand () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        ExpandCollapseProvider_Expand();
    }
    void impl_ExpandCollapseProvider_Collapse () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        ExpandCollapseProvider_Collapse();
    }
    bool impl_IsInvokeProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsInvokeProvider();
    }
    void impl_InvokeProvider_Invoke () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        InvokeProvider_Invoke();
    }
    bool impl_IsRangeValueProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsRangeValueProvider();
    }
    double impl_RangeValueProvider_GetValue () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RangeValueProvider_GetValue();
    }
    double impl_RangeValueProvider_GetMinimum () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RangeValueProvider_GetMinimum();
    }
    double impl_RangeValueProvider_GetMaximum () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RangeValueProvider_GetMaximum();
    }
    double impl_RangeValueProvider_GetSmallChange () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RangeValueProvider_GetSmallChange();
    }
    double impl_RangeValueProvider_GetLargeChange () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RangeValueProvider_GetLargeChange();
    }
    void impl_RangeValueProvider_SetValue (
        double value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        RangeValueProvider_SetValue(value);
    }
    bool impl_RangeValueProvider_IsReadOnly () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return RangeValueProvider_IsReadOnly();
    }
    bool impl_IsSelectionItemProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsSelectionItemProvider();
    }
    bool impl_SelectionItemProvider_IsSelected () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return SelectionItemProvider_IsSelected();
    }
    void impl_SelectionItemProvider_Select () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        SelectionItemProvider_Select();
    }
    void impl_SelectionItemProvider_AddToSelection () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        SelectionItemProvider_AddToSelection();
    }
    void impl_SelectionItemProvider_RemoveFromSelection () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        SelectionItemProvider_RemoveFromSelection();
    }
    IAvnAutomationPeer* impl_SelectionItemProvider_GetSelectionContainer () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return SelectionItemProvider_GetSelectionContainer()._microcom_detach();
    }
    IAvnAutomationPeer* impl_ScrollProvider_GetHorizontalScrollBar () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ScrollProvider_GetHorizontalScrollBar()._microcom_detach();
    }
    IAvnAutomationPeer* impl_ScrollProvider_GetVerticalScrollBar () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ScrollProvider_GetVerticalScrollBar()._microcom_detach();
    }
    bool impl_IsToggleProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsToggleProvider();
    }
    int impl_ToggleProvider_GetToggleState () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ToggleProvider_GetToggleState();
    }
    void impl_ToggleProvider_Toggle () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        ToggleProvider_Toggle();
    }
    bool impl_IsValueProvider () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsValueProvider();
    }
    IAvnString* impl_ValueProvider_GetValue () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ValueProvider_GetValue()._microcom_detach();
    }
    void impl_ValueProvider_SetValue (
        const char* value
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        ValueProvider_SetValue(value);
    }
    bool impl_ValueProvider_IsReadOnly () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return ValueProvider_IsReadOnly();
    }
    IAvnString* impl_GetHelpText () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetHelpText()._microcom_detach();
    }
    IAvnString* impl_GetPlaceholderText () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetPlaceholderText()._microcom_detach();
    }
    AvnLandmarkType impl_GetLandmarkType () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetLandmarkType();
    }
    int impl_GetHeadingLevel () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetHeadingLevel();
    }
    bool impl_IsPassword () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return IsPassword();
    }
    AvnLiveSetting impl_GetLiveSetting () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeer*>(this), false);
        return GetLiveSetting();
    }
};
template<>
struct MicroComImpl<IAvnAutomationPeerArray> : public MicroComImplBase<IAvnAutomationPeerArray>, public IAvnAutomationPeerArray
{
    virtual unsigned int GetCount () = 0;
    virtual HRESULT Get (
        unsigned int index,
        ComPtr<IAvnAutomationPeer>& ppv
    ) = 0;
    unsigned int impl_GetCount () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeerArray> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeerArray*>(this), false);
        return GetCount();
    }
    HRESULT impl_Get (
        unsigned int index,
        IAvnAutomationPeer** ppv
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationPeerArray> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationPeerArray*>(this), false);
        ComPtr<IAvnAutomationPeer> __microcom_ppv;
        auto __microcom_r = Get(index, __microcom_ppv);
        if (ppv) *ppv = __microcom_ppv._microcom_detach();
        return __microcom_r;
    }
};
template<>
struct MicroComImpl<IAvnAutomationNode> : public MicroComImplBase<IAvnAutomationNode>, public IAvnAutomationNode
{
    virtual void Dispose () = 0;
    virtual void ChildrenChanged () = 0;
    virtual void PropertyChanged (
        AvnAutomationProperty property
    ) = 0;
    virtual void FocusChanged () = 0;
    void impl_Dispose () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationNode> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationNode*>(this), false);
        Dispose();
    }
    void impl_ChildrenChanged () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationNode> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationNode*>(this), false);
        ChildrenChanged();
    }
    void impl_PropertyChanged (
        AvnAutomationProperty property
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationNode> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationNode*>(this), false);
        PropertyChanged(property);
    }
    void impl_FocusChanged () final
    {
        START_ARP_CALL;
        ComPtr<IAvnAutomationNode> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnAutomationNode*>(this), false);
        FocusChanged();
    }
};
template<>
struct MicroComImpl<IAvnPlatformSettings> : public MicroComImplBase<IAvnPlatformSettings>, public IAvnPlatformSettings
{
    virtual AvnPlatformThemeVariant GetPlatformTheme () = 0;
    virtual unsigned int GetAccentColor () = 0;
    virtual void RegisterColorsChange (
        const ComPtr<IAvnActionCallback>& callback
    ) = 0;
    virtual HRESULT GetPreferredLanguage (
        ComPtr<IAvnString>& ret
    ) = 0;
    virtual void RegisterLanguageChange (
        const ComPtr<IAvnActionCallback>& callback
    ) = 0;
    AvnPlatformThemeVariant impl_GetPlatformTheme () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformSettings> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformSettings*>(this), false);
        return GetPlatformTheme();
    }
    unsigned int impl_GetAccentColor () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformSettings> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformSettings*>(this), false);
        return GetAccentColor();
    }
    void impl_RegisterColorsChange (
        IAvnActionCallback* callback
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformSettings> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformSettings*>(this), false);
        ComPtr<IAvnActionCallback> __microcom_callback;
        __microcom_callback._microcom_attach(callback, false);
        RegisterColorsChange(__microcom_callback);
    }
    HRESULT impl_GetPreferredLanguage (
        IAvnString** ret
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformSettings> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformSettings*>(this), false);
        ComPtr<IAvnString> __microcom_ret;
        auto __microcom_r = GetPreferredLanguage(__microcom_ret);
        if (ret) *ret = __microcom_ret._microcom_detach();
        return __microcom_r;
    }
    void impl_RegisterLanguageChange (
        IAvnActionCallback* callback
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformSettings> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformSettings*>(this), false);
        ComPtr<IAvnActionCallback> __microcom_callback;
        __microcom_callback._microcom_attach(callback, false);
        RegisterLanguageChange(__microcom_callback);
    }
};
template<>
struct MicroComImpl<IAvnPlatformBehaviorInhibition> : public MicroComImplBase<IAvnPlatformBehaviorInhibition>, public IAvnPlatformBehaviorInhibition
{
    virtual void SetInhibitAppSleep (
        bool inhibitAppSleep,
        char* reason
    ) = 0;
    void impl_SetInhibitAppSleep (
        bool inhibitAppSleep,
        char* reason
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformBehaviorInhibition> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformBehaviorInhibition*>(this), false);
        SetInhibitAppSleep(inhibitAppSleep, reason);
    }
};
template<>
struct MicroComImpl<IAvnPlatformRenderTimer> : public MicroComImplBase<IAvnPlatformRenderTimer>, public IAvnPlatformRenderTimer
{
    virtual int RegisterTick (
        const ComPtr<IAvnActionCallback>& callback
    ) = 0;
    virtual void Start () = 0;
    virtual void Stop () = 0;
    virtual bool RunsInBackground () = 0;
    int impl_RegisterTick (
        IAvnActionCallback* callback
    ) final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformRenderTimer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformRenderTimer*>(this), false);
        ComPtr<IAvnActionCallback> __microcom_callback;
        __microcom_callback._microcom_attach(callback, false);
        return RegisterTick(__microcom_callback);
    }
    void impl_Start () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformRenderTimer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformRenderTimer*>(this), false);
        Start();
    }
    void impl_Stop () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformRenderTimer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformRenderTimer*>(this), false);
        Stop();
    }
    bool impl_RunsInBackground () final
    {
        START_ARP_CALL;
        ComPtr<IAvnPlatformRenderTimer> __microcom_self;
        __microcom_self._microcom_attach(static_cast<IAvnPlatformRenderTimer*>(this), false);
        return RunsInBackground();
    }
};
