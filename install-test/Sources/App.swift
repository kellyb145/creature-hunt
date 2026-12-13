import SwiftUI

@main
struct InstallTestApp: App {
    var body: some Scene {
        WindowGroup { InstallTestScreen() }
    }
}

/// Proves that a home-built app installs and opens on this iPad.
struct InstallTestScreen: View {
    @State private var taps = 0

    private let buildSha = Bundle.main.object(forInfoDictionaryKey: "BuildSha") as? String ?? "unknown"

    var body: some View {
        VStack(spacing: 40) {
            Text("It works!")
                .font(.system(size: 90, weight: .bold, design: .rounded))
            Button("Tapped \(taps) times") { taps += 1 }
                .font(.system(size: 40, weight: .semibold, design: .rounded))
                .buttonStyle(.borderedProminent)
            Text("Build \(buildSha)")
                .font(.system(size: 28, design: .monospaced))
                .foregroundStyle(.secondary)
        }
        .padding()
    }
}
