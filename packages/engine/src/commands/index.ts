import type { CommandHandlers } from '../step';
import { answerEvent } from './answer-event';
import { buildFloor } from './build-floor';
import { buildLobby } from './build-lobby';
import { buildTransport } from './build-transport';
import { buildShaft, resizeShaft } from './build-shaft';
import { changeFilm } from '../films';
import { configureShaft, setShaftEnabled } from './configure-shaft';
import { buildUnit } from './build-unit';
import { demolish } from './demolish';
import { addCar, removeCar } from './elevator-cars';
import { followPersonCommand, unfollowPersonCommand } from './follow-person';
import { acceptStarsCommand } from './accept-stars';
import { buyBackCondo } from './buy-back-condo';
import { buyUpgrade } from './buy-upgrade';
import { repayLoan, takeLoan } from '../loans';
import { renamePerson } from './rename-person';
import { renameUnit } from './rename-unit';
import { setListed } from './set-listed';
import { setSitePriority } from './set-site-priority';
import { setPrice } from './set-price';
import { setVenueEnabled, setVenueHours } from './set-venue-hours';

export const towerCommandHandlers: CommandHandlers = {
  answerEvent,
  buildFloor,
  buildLobby,
  buildTransport,
  buildUnit,
  buildShaft,
  resizeShaft,
  configureShaft,
  setShaftEnabled,
  addCar,
  removeCar,
  demolish,
  renameUnit,
  renamePerson,
  setPrice,
  setListed,
  buyBackCondo,
  buyUpgrade,
  takeLoan,
  repayLoan,
  setSitePriority,
  setVenueHours,
  setVenueEnabled,
  changeFilm,
  followPerson: followPersonCommand,
  unfollowPerson: unfollowPersonCommand,
  acceptStars: acceptStarsCommand,
};
