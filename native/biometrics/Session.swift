import CryptoKit
import Foundation
import LocalAuthentication
import Security

// Only the device-bound, opaque key representation and HPKE output cross
// the persistence boundary. No permanently registered key or password.
private struct Envelope: Codable {
    let deviceKey: Data
    let encapsulatedKey: Data
    let ciphertext: Data
}

@_cdecl("asura_biometric_available")
public func available() -> Int32 {
    if #available(macOS 14, *) { return SecureEnclave.isAvailable ? 1 : 0 }
    return 0
}

@_cdecl("asura_biometric_seal")
public func seal(_ source: UnsafeRawPointer, _ count: Int32, _ binding: UnsafePointer<CChar>,
                 _ output: UnsafeMutableRawPointer, _ capacity: Int32) -> Int32 {
    guard #available(macOS 14, *), count > 0, count <= 512,
          let control = SecAccessControlCreateWithFlags(nil, kSecAttrAccessibleWhenUnlockedThisDeviceOnly,
                                                       [.privateKeyUsage, .biometryCurrentSet], nil)
    else { return 0 }
    do {
        let key = try SecureEnclave.P256.KeyAgreement.PrivateKey(accessControl: control)
        var sender = try HPKE.Sender(recipientKey: key.publicKey, ciphersuite: .P256_SHA256_AES_GCM_256,
                                     info: Data(String(cString: binding).utf8))
        let plaintext = UnsafeRawBufferPointer(start: source, count: Int(count))
        let ciphertext = try sender.seal(plaintext)
        let envelope = Envelope(deviceKey: key.dataRepresentation, encapsulatedKey: sender.encapsulatedKey,
                                ciphertext: ciphertext)
        let encoder = PropertyListEncoder()
        encoder.outputFormat = .binary
        let encoded = try encoder.encode(envelope)
        guard encoded.count <= capacity else { return 0 }
        encoded.copyBytes(to: output.assumingMemoryBound(to: UInt8.self), count: encoded.count)
        return Int32(encoded.count)
    } catch { return 0 }
}

@_cdecl("asura_biometric_open")
public func openSession(_ approved: UnsafeMutableRawPointer, _ source: UnsafeRawPointer, _ count: Int32,
                        _ binding: UnsafePointer<CChar>, _ output: UnsafeMutableRawPointer, _ capacity: Int32) -> Int32 {
    guard #available(macOS 14, *), count > 0, count <= 4096 else { return 0 }
    do {
        // Reuse the exact context approved by evaluatePolicy. Never trigger a
        // second prompt, use the login password or fall back to software.
        let context = Unmanaged<LAContext>.fromOpaque(approved).takeUnretainedValue()
        context.interactionNotAllowed = true
        let encoded = Data(bytes: source, count: Int(count))
        let envelope = try PropertyListDecoder().decode(Envelope.self, from: encoded)
        let key = try SecureEnclave.P256.KeyAgreement.PrivateKey(dataRepresentation: envelope.deviceKey,
                                                                 authenticationContext: context)
        var receiver = try HPKE.Recipient(privateKey: key, ciphersuite: .P256_SHA256_AES_GCM_256,
                                          info: Data(String(cString: binding).utf8),
                                          encapsulatedKey: envelope.encapsulatedKey)
        var secret = try receiver.open(envelope.ciphertext)
        defer { secret.resetBytes(in: 0..<secret.count) }
        guard secret.count <= capacity else { return 0 }
        secret.copyBytes(to: output.assumingMemoryBound(to: UInt8.self), count: secret.count)
        return Int32(secret.count)
    } catch { return 0 }
}
