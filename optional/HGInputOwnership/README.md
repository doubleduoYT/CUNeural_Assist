# Optional virtual key bridge

Build separately. In a private integration instantiate one
`OwnedKeys<KeyCode>(ArbitrationRuntime.Shared, HGInput.SetVirtualKey)` on the main
thread. Route **all** virtual key writers through Set(key, stableSourceId, player, down).
Give each finger/button its own player ID. Give the resolved backend an automatic ID.
Release the prior automatic key on override and call ReleaseAutomatic on focus loss,
fault and shutdown. Inhibited runtime frames also clear automatic holds. Retry failed
writes before resuming. Disconnect only after player releases have drained. Hardware
input remains independent. This package does not intercept unmodified port callers.
A partial migration cannot guarantee ownership. No game files included.
