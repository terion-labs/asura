module github.com/terion-labs/asura/native/workspace-network-gateway

go 1.26.12

// Prepared and verified by scripts/prepare-gvisor-forwarding.py.
replace gvisor.dev/gvisor => ../../.deps/gvisor-69c2d17aea96-asura1

require (
	github.com/xjasonlyu/tun2socks/v2 v2.7.0
	golang.org/x/crypto v0.62.0
	golang.org/x/net v0.65.0
	golang.org/x/sys v0.51.0
	golang.zx2c4.com/wireguard v0.0.0-20260522210424-ecfc5a8d5446
	gvisor.dev/gvisor v0.0.0-20260701204157-69c2d17aea96
)

require (
	github.com/google/btree v1.1.3 // indirect
	github.com/google/uuid v1.6.0 // indirect
	go.uber.org/atomic v1.12.0 // indirect
	go.uber.org/multierr v1.11.0 // indirect
	go.uber.org/zap v1.28.0 // indirect
	golang.org/x/exp v0.0.0-20260611194520-c48552f49976 // indirect
	golang.org/x/time v0.16.0 // indirect
	golang.zx2c4.com/wintun v0.0.0-20230126152724-0fa3db229ce2 // indirect
)
