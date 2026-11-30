import { describe, expect, it } from 'vitest';
import { drawGroups } from '../src/build.mjs';
import { condoGroup } from '../src/groups/condo.mjs';
import { hotelGroup } from '../src/groups/hotel.mjs';
import { cleaningGroup } from '../src/groups/cleaning.mjs';
import { fastFoodGroup } from '../src/groups/fast-food.mjs';
import { securityGroup } from '../src/groups/security.mjs';
import { medicalGroup } from '../src/groups/medical.mjs';
import { restaurantGroup } from '../src/groups/restaurant.mjs';
import { retailGroup } from '../src/groups/retail.mjs';
import { parkingGroup } from '../src/groups/parking.mjs';
import { obradorGroup } from '../src/groups/obrador.mjs';
import { libraryGroup } from '../src/groups/library.mjs';
import { loungeGroup } from '../src/groups/lounge.mjs';
import { coworkingGroup } from '../src/groups/coworking.mjs';
import { gymGroup } from '../src/groups/gym.mjs';
import { spaGroup } from '../src/groups/spa.mjs';
import { daycareGroup } from '../src/groups/daycare.mjs';
import { viewpointGroup } from '../src/groups/viewpoint.mjs';
import { terraceGroup } from '../src/groups/terrace.mjs';
import { helipadGroup } from '../src/groups/helipad.mjs';
import { poolGroup } from '../src/groups/pool.mjs';
import { housekeepingGroup } from '../src/groups/housekeeping.mjs';
import { officeGroup } from '../src/groups/office.mjs';
import { colorIndex } from '../src/palette.mjs';

// People walk into rooms as people; no interior prop may have a person drawn into it.
const SKIN = ['skin-light', 'skin-mid', 'skin-dark'].map(colorIndex);

describe('interior props', () => {
  it('never draw a person', () => {
    for (const { sprites } of drawGroups([
      officeGroup,
      condoGroup,
      hotelGroup,
      housekeepingGroup,
      cleaningGroup,
      fastFoodGroup,
      securityGroup,
      medicalGroup,
      restaurantGroup,
      retailGroup,
      parkingGroup,
      obradorGroup,
      libraryGroup,
      loungeGroup,
      coworkingGroup,
      gymGroup,
      spaGroup,
      daycareGroup,
      viewpointGroup,
      terraceGroup,
      helipadGroup,
      poolGroup,
    ])) {
      for (const { id, canvas } of sprites) {
        expect(
          canvas.pixels.some((index) => SKIN.includes(index)),
          id,
        ).toBe(false);
      }
    }
  });
});
