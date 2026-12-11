import { Component, type ErrorInfo, type ReactNode } from 'react';
import { Button } from '../components/button';

type Props = {
  /** Already translated name of the section, for example "stores table". */
  readonly sectionName: string;
  /** Reports the crash (log, telemetry). The boundary itself never swallows it silently. */
  readonly onError: (error: Error, info: ErrorInfo) => void;
  readonly reloadLabel: string;
  readonly message: (sectionName: string) => string;
  readonly children: ReactNode;
};

type State = { readonly failed: boolean };

/** Contains a render crash to one section, so the header, sidebar and filters stay usable. */
export class SectionBoundary extends Component<Props, State> {
  override state: State = { failed: false };

  static getDerivedStateFromError(): State {
    return { failed: true };
  }

  override componentDidCatch(error: Error, info: ErrorInfo): void {
    this.props.onError(error, info);
  }

  override render(): ReactNode {
    if (!this.state.failed) return this.props.children;
    return (
      <div
        role="alert"
        className="flex flex-col items-start gap-2 rounded-md border border-danger-fg bg-danger-bg p-4 text-danger-fg"
      >
        <p>{this.props.message(this.props.sectionName)}</p>
        <Button variant="secondary" onClick={() => this.setState({ failed: false })}>
          {this.props.reloadLabel}
        </Button>
      </div>
    );
  }
}
