import {
  clientMessage,
  type ClientMessage,
  type Command,
  type CommandResult,
  type HeatKind,
  type InspectTarget,
  type ServerMessage,
} from '@tower-magnate/shared';

/** The part of the game socket the client API uses. */
export interface MessageSender {
  send(message: ClientMessage): boolean;
}

/** What a command ends in when the server never saw it. */
function notSent(id: string): CommandResult {
  return { id, ok: false, step: 0, error: 'INVALID_COMMAND' };
}

/**
 * The one place the UI sends commands and inspect targets through. Every
 * command gets a fresh id, and its promise settles with the matching
 * `commandResult`.
 */
export class CommandClient {
  private nextId = 1;
  private readonly pending = new Map<string, (result: CommandResult) => void>();
  private readonly rejectionListeners = new Set<(code: string) => void>();

  constructor(private readonly sender: MessageSender) {}

  /** Called with the error code of every rejected command and every server error. */
  onRejection(listener: (code: string) => void): () => void {
    this.rejectionListeners.add(listener);
    return () => {
      this.rejectionListeners.delete(listener);
    };
  }

  private reject(code: string): void {
    for (const listener of this.rejectionListeners) {
      listener(code);
    }
  }

  receive(message: ServerMessage): void {
    if (message.t === 'error') {
      this.reject(message.p.code);
      return;
    }
    if (message.t !== 'commandResult') {
      return;
    }
    if (!message.p.ok) {
      this.reject(message.p.error);
    }
    const settle = this.pending.get(message.p.id);
    if (settle !== undefined) {
      this.pending.delete(message.p.id);
      settle(message.p);
    }
  }

  /** The socket dropped: commands still waiting will never be answered. */
  abandonPending(): void {
    for (const [id, settle] of this.pending) {
      settle(notSent(id));
      this.reject('INVALID_COMMAND');
    }
    this.pending.clear();
  }

  send(command: Command): Promise<CommandResult> {
    const id = `c${this.nextId++}`;
    return new Promise((resolve) => {
      this.pending.set(id, resolve);
      if (!this.sender.send(clientMessage('command', { id, command }))) {
        this.pending.delete(id);
        resolve(notSent(id));
      }
    });
  }

  renameUnit(unitId: string, name: string): Promise<CommandResult> {
    return this.send({ type: 'renameUnit', unitId, name });
  }

  setPrice(unitId: string, price: number): Promise<CommandResult> {
    return this.send({ type: 'setPrice', unitId, price });
  }

  setListed(unitId: string, listed: boolean): Promise<CommandResult> {
    return this.send({ type: 'setListed', unitId, listed });
  }

  buyUpgrade(unitId: string, upgradeId: string): Promise<CommandResult> {
    return this.send({ type: 'buyUpgrade', unitId, upgradeId });
  }

  takeLoan(amount: number): Promise<CommandResult> {
    return this.send({ type: 'takeLoan', amount });
  }

  repayLoan(amount: number): Promise<CommandResult> {
    return this.send({ type: 'repayLoan', amount });
  }

  setSitePriority(unitId: string, priority: boolean): Promise<CommandResult> {
    return this.send({ type: 'setSitePriority', unitId, priority });
  }

  setVenueEnabled(unitId: string, enabled: boolean): Promise<CommandResult> {
    return this.send({ type: 'setVenueEnabled', unitId, enabled });
  }

  setVenueHours(unitId: string, open: number, close: number): Promise<CommandResult> {
    return this.send({ type: 'setVenueHours', unitId, open, close });
  }

  changeFilm(unitId: string): Promise<CommandResult> {
    return this.send({ type: 'changeFilm', unitId });
  }

  renamePerson(personId: string, name: string): Promise<CommandResult> {
    return this.send({ type: 'renamePerson', personId, name });
  }

  followPerson(personId: string): Promise<CommandResult> {
    return this.send({ type: 'followPerson', personId });
  }

  unfollowPerson(personId: string): Promise<CommandResult> {
    return this.send({ type: 'unfollowPerson', personId });
  }

  /** The player accepted the new rating message; the server's clock runs again. */
  acceptStars(): Promise<CommandResult> {
    return this.send({ type: 'acceptStars' });
  }

  /** Asks the server for a heat map once a game minute; null stops them. */
  heat(kind: HeatKind | null): void {
    this.sender.send(clientMessage('heat', { kind }));
  }

  inspect(target: InspectTarget | null): void {
    this.sender.send(clientMessage('inspect', { target }));
  }

  inspectAdd(target: InspectTarget): void {
    this.sender.send(clientMessage('inspectAdd', { target }));
  }

  inspectRemove(target: InspectTarget): void {
    this.sender.send(clientMessage('inspectRemove', { target }));
  }
}
