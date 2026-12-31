/*
    Sopwith 3
    Copyright (C) 1984-2000  David L. Clark
    Copyright (C) 1999-2001  Andrew Jenner
    Copyright (C) 2001-2003  Jornand de Buisonjé

    This program is free software; you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation; either version 2 of the License, or
    (at your option) any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with this program; if not, write to the Free Software
    Foundation, Inc., 59 Temple Place, Suite 330, Boston, MA  02111-1307  USA
*/
#ifndef SOPWITH_NETWORK_CPP
#define SOPWITH_NETWORK_CPP

#include "network.h"

#ifdef HAWKNL
#include "hawknl/network.h"
#elif defined(LIBNET)
#include "libnet/network.h"
#else
/* There is no network. For reference games of several players, SOPWITH_REMOTE gives the keys of the others from tapes,
   such as "local=1;0=a.tape;2=b.tape": this player's position, and a tape for each other position. */
#include <cstdlib>
#include <fstream>
#include <map>
#include <sstream>
#include <string>
#include "sopwith.h"
#include "sw_excep.h"

extern int playerindex;
extern int remoteplanes;

bool networkavailable=std::getenv("SOPWITH_REMOTE")!=0;

namespace {

struct Remotetape {
  std::ifstream file;
  int nextframe;
  int nextkeys;
  int keys;
};

std::map<int,Remotetape*> remotetapes;

int readshort(std::istream& in)
{
  const int low=in.get(),high=in.get();
  return in ? static_cast<short>(low|(high<<8)) : -1;
}

}  // namespace

void initnetwork()
{
  std::istringstream settings(std::getenv("SOPWITH_REMOTE"));
  std::string entry;
  while (std::getline(settings,entry,';')) {
    const std::string::size_type equals=entry.find('=');
    const std::string name=entry.substr(0,equals),value=entry.substr(equals+1);
    if (name=="local")
      playerindex=std::atoi(value.c_str());
    else if (name!="computers") { /* -E gives the game that number. */
      Remotetape* tape=new Remotetape;
      tape->file.open(value.c_str(),std::ios::binary);
      if (!tape->file)
        throw sw_excep("Unable to open the tape of another player");
      readshort(tape->file); /* seed */
      readshort(tape->file); /* history buffer size */
      tape->nextframe=readshort(tape->file);
      tape->nextkeys=readshort(tape->file);
      tape->keys=0;
      remotetapes[std::atoi(name.c_str())]=tape;
      ++remoteplanes;
    }
  }
}

void deinitnetwork() {}

void putremotekeys(int /*keys*/) {}

int getremotekeys(int position)
{
  Remotetape& tape=*remotetapes[position];
  if (tape.file && tape.nextframe==framecounter) {
    tape.keys=tape.nextkeys;
    tape.nextframe=readshort(tape.file);
    tape.nextkeys=readshort(tape.file);
  }
  return tape.keys;
}
#endif

#endif /* SOPWITH_NETWORK_CPP */
