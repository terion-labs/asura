//go:build race && arm64

package host

import (
	"testing"

	gvsync "gvisor.dev/gvisor/pkg/sync"
)

// gVisor uses this operation when parking a packet worker. A failed swap
// with a matching value leaves it spinning instead of waiting for packets.
func TestGVisorWorkerSleepCompareAndSwap(t *testing.T) {
	value := uintptr(1)
	if !gvsync.RaceUncheckedAtomicCompareAndSwapUintptr(&value, 1, 42) || value != 42 {
		t.Fatalf("matching swap did not store the new value: got %d", value)
	}
	if gvsync.RaceUncheckedAtomicCompareAndSwapUintptr(&value, 1, 77) || value != 42 {
		t.Fatalf("mismatched swap did not preserve the current value: got %d", value)
	}
}
