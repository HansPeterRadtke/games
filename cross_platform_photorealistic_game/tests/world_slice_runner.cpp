#include "game_core.hpp"
#include <cstdint>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <string>

using namespace gamecore;

static World make_world() { World w; populate_workshop_slice(w); return w; }

int main(int argc,char** argv) {
  const std::string save_path = argc>1 ? argv[1] : "world_slice.save";
  World world=make_world();
  std::uint64_t seq=1;
  bool interacted=false;
  for(int tick=0; tick<720; ++tick) {
    double x=1.0, z=0.0;
    if(tick>300 && tick<480) z=0.35;
    world.enqueue(InputCommand(InputCommand::Type::Move,x,0,z,seq++));
    if(tick==90 || tick==330) world.enqueue(InputCommand(InputCommand::Type::Jump,0,0,0,seq++));
    if(tick==570) interacted=world.interact(42);
    world.step();
  }
  const auto before=world.player().transform.position;
  const auto snapshot=world.save_snapshot();
  std::ofstream out(save_path,std::ios::binary);
  if(!out) { std::cerr << "FAIL cannot write save " << save_path << "\n"; return 2; }
  out.write(snapshot.data(),static_cast<std::streamsize>(snapshot.size()));
  out.close();
  World restored;
  if(!restored.load_snapshot(snapshot)) { std::cerr << "FAIL snapshot reload\n"; return 3; }
  const auto after=restored.player().transform.position;
  const bool same=before.x==after.x && before.y==after.y && before.z==after.z;
  const bool activated=!restored.interactables().empty() && restored.interactables().front().activated;
  std::cout << std::fixed << std::setprecision(3)
            << "WORLD_SLICE_PASS player=(" << after.x << "," << after.y << "," << after.z
            << ") interacted=" << (interacted?1:0)
            << " persisted=" << (same?1:0)
            << " activated_after_load=" << (activated?1:0)
            << " save_bytes=" << snapshot.size() << "\n";
  return (same && interacted && activated) ? 0 : 4;
}
