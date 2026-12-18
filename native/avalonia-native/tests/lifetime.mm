// Exercise the real Objective-C bridge, including the owning SetNode contract.
// A managed peer finalizer is represented by TestPeer's destructor.
#define COM_GUIDS_MATERIALIZE
#include "comimpl.h"
#include "avalonia-native.h"
#import "automation.h"
#include <cstdio>
#include <cstdlib>

@interface AvnAccessibilityElement (LifetimeTest)
- (void)recalculateChildren;
@end

static void require(bool condition, const char* message)
{
    if (!condition) { std::fprintf(stderr, "%s\n", message); std::exit(1); }
}

template<class T>
static unsigned references(const ComPtr<T>& value)
{
    auto count = value->AddRef();
    value->Release();
    return count - 1;
}

class TestArray : public ComSingleObject<IAvnAutomationPeerArray, &IID_IAvnAutomationPeerArray>
{
    ComPtr<IAvnAutomationPeer> child;
public:
    FORWARD_IUNKNOWN()
    static int live;
    explicit TestArray(const ComPtr<IAvnAutomationPeer>& value) : child(value) { ++live; }
    ~TestArray() override { --live; }
    unsigned int GetCount() override { return child ? 1 : 0; }
    HRESULT Get(unsigned int index, ComPtr<IAvnAutomationPeer>& value) override
    {
        if (index != 0 || !child) return E_INVALIDARG;
        value = child;
        return S_OK;
    }
};
int TestArray::live = 0;

class TestPeer : public ComSingleObject<IAvnAutomationPeer, &IID_IAvnAutomationPeer>
{
    // AvnAutomationPeer.SetNode clones the reference supplied by the callback.
    ComPtr<IAvnAutomationNode> node;
public:
    FORWARD_IUNKNOWN()
    static int live;
    ComPtr<IAvnAutomationPeer> child;
    TestPeer() { ++live; }
    ~TestPeer() override { --live; }
    ComPtr<IAvnAutomationNode> GetNode() override { return node; }
    void SetNode(const ComPtr<IAvnAutomationNode>& value) override
    {
        require(node == nullptr, "SetNode called twice for the same managed peer");
        node = value;
    }
    ComPtr<IAvnAutomationPeerArray> GetChildren() override { return comnew<TestArray>(child); }
    ComPtr<IAvnAutomationPeer> GetParent() override { return child; }
    ComPtr<IAvnAutomationPeer> GetRootPeer() override { return child; }
    ComPtr<IAvnAutomationPeer> GetVisualRoot() override { return child; }
    ComPtr<IAvnAutomationPeer> ScrollProvider_GetHorizontalScrollBar() override { return child; }
    ComPtr<IAvnAutomationPeer> ScrollProvider_GetVerticalScrollBar() override { return child; }
    ComPtr<IAvnString> GetAcceleratorKey() override { return {}; }
    ComPtr<IAvnString> GetAccessKey() override { return {}; }
    AvnAutomationControlType GetAutomationControlType() override { return {}; }
    ComPtr<IAvnString> GetAutomationId() override { return {}; }
    AvnRect GetBoundingRectangle() override { return {}; }
    ComPtr<IAvnString> GetClassName() override { return {}; }
    ComPtr<IAvnAutomationPeer> GetLabeledBy() override { return {}; }
    ComPtr<IAvnString> GetName() override { return {}; }
    ComPtr<IAvnAutomationPeer> GetTemplatedParent() override { return {}; }
    bool HasKeyboardFocus() override { return {}; }
    bool IsContentElement() override { return {}; }
    bool IsControlElement() override { return {}; }
    bool IsEnabled() override { return {}; }
    bool IsKeyboardFocusable() override { return {}; }
    void SetFocus() override {  }
    bool HasContextMenu() override { return {}; }
    bool ShowContextMenu() override { return {}; }
    void BringIntoView() override {  }
    bool IsInteropPeer() override { return {}; }
    void* InteropPeer_GetNativeControlHandle() override { return {}; }
    bool IsRootProvider() override { return {}; }
    ComPtr<IAvnWindowBase> RootProvider_GetWindow() override { return {}; }
    ComPtr<IAvnAutomationPeer> RootProvider_GetFocus() override { return {}; }
    ComPtr<IAvnAutomationPeer> RootProvider_GetPeerFromPoint(AvnPoint point) override { (void)point; return {}; }
    bool IsEmbeddedRootProvider() override { return {}; }
    ComPtr<IAvnAutomationPeer> EmbeddedRootProvider_GetFocus() override { return {}; }
    ComPtr<IAvnAutomationPeer> EmbeddedRootProvider_GetPeerFromPoint(AvnPoint point) override { (void)point; return {}; }
    bool IsExpandCollapseProvider() override { return {}; }
    bool ExpandCollapseProvider_GetIsExpanded() override { return {}; }
    bool ExpandCollapseProvider_GetShowsMenu() override { return {}; }
    void ExpandCollapseProvider_Expand() override {  }
    void ExpandCollapseProvider_Collapse() override {  }
    bool IsInvokeProvider() override { return {}; }
    void InvokeProvider_Invoke() override {  }
    bool IsRangeValueProvider() override { return {}; }
    double RangeValueProvider_GetValue() override { return {}; }
    double RangeValueProvider_GetMinimum() override { return {}; }
    double RangeValueProvider_GetMaximum() override { return {}; }
    double RangeValueProvider_GetSmallChange() override { return {}; }
    double RangeValueProvider_GetLargeChange() override { return {}; }
    void RangeValueProvider_SetValue(double value) override { (void)value;  }
    bool RangeValueProvider_IsReadOnly() override { return {}; }
    bool IsSelectionItemProvider() override { return {}; }
    bool SelectionItemProvider_IsSelected() override { return {}; }
    void SelectionItemProvider_Select() override {  }
    void SelectionItemProvider_AddToSelection() override {  }
    void SelectionItemProvider_RemoveFromSelection() override {  }
    ComPtr<IAvnAutomationPeer> SelectionItemProvider_GetSelectionContainer() override { return {}; }
    bool IsToggleProvider() override { return {}; }
    int ToggleProvider_GetToggleState() override { return {}; }
    void ToggleProvider_Toggle() override {  }
    bool IsValueProvider() override { return {}; }
    ComPtr<IAvnString> ValueProvider_GetValue() override { return {}; }
    void ValueProvider_SetValue(const char* value) override { (void)value;  }
    bool ValueProvider_IsReadOnly() override { return {}; }
    ComPtr<IAvnString> GetHelpText() override { return {}; }
    ComPtr<IAvnString> GetPlaceholderText() override { return {}; }
    AvnLandmarkType GetLandmarkType() override { return {}; }
    int GetHeadingLevel() override { return {}; }
    bool IsPassword() override { return {}; }
    AvnLiveSetting GetLiveSetting() override { return {}; }
};
int TestPeer::live = 0;

int main()
{
    @autoreleasepool
    {
        auto peer = comnew<TestPeer>();
        peer->child = comnew<TestPeer>();
        __weak id retired = nil;
        for (int incarnation = 0; incarnation < 20; ++incarnation)
        {
            @autoreleasepool
            {
                AvnAccessibilityElement* element = [AvnAccessibilityElement acquire:peer];
                require(element != nil, "Cannot recreate a released accessibility element");
                retired = element;
                for (int refresh = 0; refresh < 100; ++refresh)
                {
                    @autoreleasepool
                    {
                        [element recalculateChildren];
                        require([[element accessibilityChildren] count] == 1, "Missing accessible child");
                        require([AvnAccessibilityElement acquire:peer] == element, "Element identity changed");
                        (void)[element accessibilityParent];
                        (void)[element accessibilityTopLevelUIElement];
                        (void)[element accessibilityWindow];
                        (void)[element accessibilityHorizontalScrollBar];
                        (void)[element accessibilityVerticalScrollBar];
                    }
                    require(TestArray::live == 0, "Accessibility refresh leaked a children array");
                    require(references(peer) == 2, "Accessibility refresh leaked a peer reference");
                    require(references(peer->child) == 2, "Accessibility query leaked a child reference");
                    auto node = peer->GetNode();
                    require(references(node) == 2, "Accessibility query leaked a node reference");
                }
                element = nil;
            }
            require(retired == nil, "Notification node retained a removed accessibility element");
            require(references(peer) == 1, "Removed element retained its managed peer");
            require(references(peer->child) == 1, "Removed element retained its child peer");
        }
    }
    require(TestPeer::live == 0 && TestArray::live == 0, "Peers survived their finalization");
    std::puts("PASS macOS accessibility: 2,000 refreshes, balanced COM references, removed elements released and recreated");
}
