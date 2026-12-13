import { Component, type ReactNode } from "react";

export class WidgetBoundary extends Component<{ name: string; children: ReactNode }, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  render() {
    return this.state.failed ? <p className="text-amber-400">{this.props.name} failed</p> : this.props.children;
  }
}
