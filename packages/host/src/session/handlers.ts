import { PROTOCOL_VERSION, serverMessage } from '@tower-magnate/shared';
import { CLOSE_CODES, sendError, sendMessage, type MessageHandlers } from '../port';
import type { TowerRunner } from '../runner/tower-runner';
import type { DeltaBroadcaster } from './delta-broadcaster';
import type { Inspections } from './inspections';
import type { Viewports } from './viewports';

export interface TowerSocketDependencies {
  runner: TowerRunner;
  viewports: Viewports;
  broadcaster: DeltaBroadcaster;
  inspections: Inspections;
}

/**
 * `hello` joins the socket to its tower and answers with a snapshot; a second `hello` on the
 * same socket asks for a fresh one and drops its inspect target. Deltas follow from the broadcaster. `command` is queued on the
 * runner and answered with its `commandResult`.
 */
export function towerSocketHandlers({
  runner,
  viewports,
  broadcaster,
  inspections,
}: TowerSocketDependencies): MessageHandlers {
  return {
    hello: async (message, { socket, identity, join }) => {
      if (message.v !== PROTOCOL_VERSION || message.p.protocol !== PROTOCOL_VERSION) {
        sendError(socket, 'PROTOCOL_MISMATCH', `The server speaks protocol ${PROTOCOL_VERSION}`);
        socket.close(CLOSE_CODES.protocolMismatch, 'Protocol mismatch');
        return;
      }
      join();
      inspections.clear(socket);
      await runner.resume(identity.towerId);
      const state = runner.stateOf(identity.towerId);
      if (state) {
        broadcaster.sendSnapshot(socket, broadcaster.snapshotFor(socket, identity.towerId, state));
      }
    },
    command: async (message, { socket, identity }) => {
      const result = await runner.submit(identity.towerId, message.p);
      sendMessage(socket, serverMessage('commandResult', result));
      const { command } = message.p;
      if (result.ok && (command.type === 'setPrice' || command.type === 'renameUnit')) {
        inspections.pushChange(socket, 'unit', command.unitId);
      } else if (result.ok && command.type === 'renamePerson') {
        inspections.pushChange(socket, 'person', command.personId);
      }
    },
    invalidCommand: (id, { socket, identity }) => {
      const step = runner.stateOf(identity.towerId)?.step ?? 0;
      sendMessage(
        socket,
        serverMessage('commandResult', { id, ok: false, step, error: 'INVALID_COMMAND' }),
      );
    },
    inspect: (message, { socket, identity }) => {
      if (!inspections.set(socket, identity.towerId, message.p.target)) {
        sendError(
          socket,
          'INVALID_COMMAND',
          'Only units, shafts and people can be inspected so far',
        );
      }
    },
    inspectAdd: (message, { socket, identity }) => {
      const result = inspections.add(socket, identity.towerId, message.p.target);
      if (result === 'limit') {
        sendError(socket, 'INSPECT_LIMIT', 'At most 5 targets can be inspected at once');
      } else if (result === 'unsupported') {
        sendError(
          socket,
          'INVALID_COMMAND',
          'Only units, shafts and people can be inspected so far',
        );
      }
    },
    inspectRemove: (message, { socket }) => {
      inspections.remove(socket, message.p.target);
    },
    viewport: (message, { socket }) => {
      viewports.update(socket, message.p);
    },
    heat: (message, { socket }) => {
      broadcaster.setHeat(socket, message.p.kind);
    },
    setSpeed: async (message, { identity }) => {
      if (runner.stateOf(identity.towerId) !== undefined) {
        await runner.setSpeed(identity.towerId, message.p.speed);
      }
    },
    ping: (message, { socket, identity }) => {
      const serverStep = runner.stateOf(identity.towerId)?.step ?? 0;
      sendMessage(socket, serverMessage('pong', { clientTime: message.p.clientTime, serverStep }));
    },
  };
}
