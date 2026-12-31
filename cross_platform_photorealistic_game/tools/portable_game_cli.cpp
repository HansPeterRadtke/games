// A real, low-resource playable text interface over the same authoritative
// simulation used by Unity and Unreal. No graphical host or engine required.
#include "game_core.hpp"
#include <cmath>
#include <cstdint>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <limits>
#include <sstream>
#include <string>

namespace {
using namespace gamecore;
void status(const World& world) {
  const auto& p=world.player();
  bool collected=false;
  for(const auto& item:world.interactables())
    if(item.id==WorldSliceLayout::ArtifactId) collected=item.activated;
  std::cout << std::fixed << std::setprecision(3)
            << "STATE tick=" << world.tick()
            << " x=" << p.transform.position.x << " y=" << p.transform.position.y
            << " z=" << p.transform.position.z
            << " grounded=" << (p.grounded?1:0)
            << " artifact=" << (collected?1:0) << '\n';
}
}
int main(int argc,char** argv) {
  using namespace gamecore;
  if(argc!=1) { std::cerr << "Usage: portable_game_cli < commands.txt\n"; return 64; }
  World world;
  populate_workshop_slice(world);
  std::uint64_t sequence=0;
  std::cout << "WORKSHOP_CLI_READY commands: move X Z TICKS, jump, step TICKS, interact, save PATH, load PATH, status, help, quit\n";
  std::string line;
  while(std::getline(std::cin,line)) {
    if(line.size()>512) { std::cout << "ERROR command too long\n"; continue; }
    std::istringstream input(line);
    std::string op,extra;
    if(!(input>>op) || op[0]=='#') continue;
    if(op=="quit") { if(input>>extra) {std::cout<<"ERROR quit arguments\n";continue;} break; }
    if(op=="help") { std::cout<<"HELP move X Z TICKS | jump | step TICKS | interact | save PATH | load PATH | status | quit\n";continue; }
    if(op=="status") { status(world); continue; }
    if(op=="jump") {
      if(input>>extra) {std::cout<<"ERROR jump arguments\n";continue;}
      world.enqueue(InputCommand(InputCommand::Type::Jump,0,0,0,++sequence));
      world.step(); std::cout<<"JUMP_OK\n"; status(world); continue;
    }
    if(op=="interact") {
      if(input>>extra) {std::cout<<"ERROR interact arguments\n";continue;}
      const bool ok=world.interact(WorldSliceLayout::ArtifactId);
      std::cout<<(ok?"INTERACT_OK":"INTERACT_OUT_OF_RANGE_OR_ALREADY_COLLECTED")<<'\n';
      status(world);continue;
    }
    if(op=="move" || op=="step") {
      double x=0,z=0;
      long long ticks=0;
      if(op=="move") {
        if(!(input>>x>>z>>ticks) || (input>>extra) || !std::isfinite(x) || !std::isfinite(z) ||
           std::abs(x)>1 || std::abs(z)>1 || ticks<1 || ticks>7200) {
          std::cout<<"ERROR move expects finite X Z in [-1,1] and 1..7200 ticks\n";continue;
        }
      } else if(!(input>>ticks) || (input>>extra) || ticks<1 || ticks>7200) {
        std::cout<<"ERROR step expects 1..7200 ticks\n";continue;
      }
      for(long long i=0;i<ticks;i++) {
        if(op=="move") world.enqueue(InputCommand(InputCommand::Type::Move,x,0,z,++sequence));
        world.step();
      }
      std::cout<<"STEP_OK ticks="<<ticks<<'\n';status(world);continue;
    }
    if(op=="save" || op=="load") {
      std::string path;
      if(!(input>>path) || (input>>extra) || path.size()>240) {
        std::cout<<"ERROR path argument\n";continue;
      }
      if(op=="save") {
        const std::string bytes=world.save_snapshot();
        if(bytes.empty() || bytes.size()>16*1024*1024) {std::cout<<"SAVE_FAIL\n";continue;}
        std::ofstream out(path.c_str(),std::ios::binary|std::ios::trunc);
        out.write(bytes.data(),static_cast<std::streamsize>(bytes.size()));
        std::cout<<(out.good()?"SAVE_OK":"SAVE_FAIL")<<'\n';
      } else {
        std::ifstream in(path.c_str(),std::ios::binary|std::ios::ate);
        if(!in || in.tellg()<=0 || in.tellg()>16*1024*1024) {std::cout<<"LOAD_FAIL\n";continue;}
        const auto n=static_cast<std::size_t>(in.tellg());
        in.seekg(0);
        std::string bytes(n,'\0');
        in.read(&bytes[0],static_cast<std::streamsize>(n));
        std::cout<<((in.good() && world.load_snapshot(bytes))?"LOAD_OK":"LOAD_FAIL")<<'\n';
      }
      status(world);continue;
    }
    std::cout<<"ERROR unknown command\n";
  }
  std::cout<<"WORKSHOP_CLI_EXIT\n";
}
