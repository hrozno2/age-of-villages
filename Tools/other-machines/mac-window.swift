// mac-window <pid> <x> <y> <height>: prints the process's window and clicks at that place inside its content, which is
// <height> high under the title bar (points).
import CoreGraphics
import Foundation
let pid = Int(CommandLine.arguments[1]) ?? 0, x = Double(CommandLine.arguments[2])!, y = Double(CommandLine.arguments[3])!, high = Double(CommandLine.arguments[4])!
let all = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] ?? []
for w in all where w[kCGWindowOwnerPID as String] as? Int == pid {
  let b = CGRect(dictionaryRepresentation: w[kCGWindowBounds as String] as! CFDictionary)!
  if b.height < 300 { continue }
  let bar = max(0, b.height - high)
  let at = CGPoint(x: b.minX + x, y: b.minY + bar + y)
  print("window \(b), clicking \(at)")
  for kind in [CGEventType.mouseMoved, .leftMouseDown, .leftMouseUp] {
    CGEvent(mouseEventSource: nil, mouseType: kind, mouseCursorPosition: at, mouseButton: .left)?.post(tap: .cghidEventTap)
    usleep(300_000)
  }
  break
}
