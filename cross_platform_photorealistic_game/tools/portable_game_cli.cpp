// A real, low-resource playable text interface over the same authoritative
// simulation used by Unity and Unreal. No graphical host or engine required.
#include "game_core.hpp"
#include <cmath>
#include <cstddef>
#include <cstdio>
#include <algorithm>
#include <cstdint>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <limits>
#include <sstream>
#include <string>

namespace {
using namespace gamecore;
// A portable SVG top-down frame of the actual simulation state. All world
// positions and collectible status come from the authoritative core.
bool render_map(const World& world,const std::string& path) {
  std::ofstream out(path.c_str(),std::ios::binary|std::ios::trunc);
  if(!out) return false;
  const auto sx=[](double x){return 52.0+(x+4.0)*50.0;};
  const auto sz=[](double z){return 52.0+(3.0-z)*50.0;};
  out<<"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 820 440\" width=\"820\" height=\"440\">\n"
     <<"<rect width=\"820\" height=\"440\" fill=\"#121d2b\"/>\n"
     <<"<rect x=\"52\" y=\"52\" width=\"700\" height=\"300\" fill=\"#344b45\" stroke=\"#a6c5a6\" stroke-width=\"2\"/>\n";
  // Read the same named neutral-space geometry used by Unity, Unreal and GLB.
  for(const auto& box:workshop_presentation_boxes()) {
    if(box.name.find("FloorSlab_")==0) continue;
    const bool wood=box.name.find("Workbench")==0 || box.name.find("WorkshopShelf_")==0;
    const bool safety=box.name=="SafetyStripe";
    const double x=sx(box.center.x-box.size.x/2),y=sz(box.center.z+box.size.z/2);
    out<<"<rect x=\""<<x<<"\" y=\""<<y<<"\" width=\""<<box.size.x*50
       <<"\" height=\""<<box.size.z*50<<"\" fill=\""
       <<(safety?"#e3a72e":wood?"#9b7955":"#67849b")<<"\"/>\n";
  }
  // The actual collision obstacles are intentionally visible, not inferred
  // from the decorative geometry or an engine-specific scene copy.
  out<<"<rect x=\""<<sx(WorldSliceLayout::FenceMinX)<<"\" y=\""<<sz(WorldSliceLayout::FenceMaxZ)
     <<"\" width=\""<<(WorldSliceLayout::FenceMaxX-WorldSliceLayout::FenceMinX)*50
     <<"\" height=\""<<(WorldSliceLayout::FenceMaxZ-WorldSliceLayout::FenceMinZ)*50
     <<"\" fill=\"#c95c59\"/>\n";
  bool collected=false;
  for(const auto& item:world.interactables()) if(item.id==WorldSliceLayout::ArtifactId) collected=item.activated;
  if(!collected) out<<"<circle cx=\""<<sx(WorldSliceLayout::ArtifactX)<<"\" cy=\""
                    <<sz(WorldSliceLayout::ArtifactZ)<<"\" r=\"11\" fill=\"#ffd94a\"/>\n";
  const auto& player=world.player();
  out<<"<circle id=\"player\" cx=\""<<sx(player.transform.position.x)<<"\" cy=\""
     <<sz(player.transform.position.z)<<"\" r=\"12\" fill=\"#48d5db\" stroke=\"#efffff\" stroke-width=\"2\"/>\n"
     <<"<text x=\"52\" y=\"390\" fill=\"#ffffff\" font-size=\"17\">Tick "<<world.tick()
     <<" | Artifact "<<(collected?"collected":"available")<<" | Player height "
     <<std::fixed<<std::setprecision(2)<<player.transform.position.y<<" m</text>\n</svg>\n";
  return out.good();
}

// A second view of the same authoritative world, using the shared 45-node
// neutral-space presentation layout. This is a portable SVG preview, not an
// engine render or a substitute for target-host graphical acceptance.
bool render_isometric(const World& world,const std::string& path) {
  std::ofstream out(path.c_str(),std::ios::binary|std::ios::trunc);
  if(!out) return false;
  struct P { double x,y; };
  const auto project=[](double x,double y,double z)->P {
    return P{600.0+(x-z)*34.0,380.0-(x+z)*17.0-y*48.0};
  };
  const auto point=[&](const Vec3& v)->P { return project(v.x,v.y,v.z); };
  const auto poly=[&](const P* pts,std::size_t n,const std::string& fill,const std::string& stroke) {
    out<<"<polygon points=\"";
    for(std::size_t i=0;i<n;i++) out<<pts[i].x<<","<<pts[i].y<<(i+1==n?"":" ");
    out<<"\" fill=\""<<fill<<"\" stroke=\""<<stroke<<"\" stroke-width=\"1.2\" stroke-linejoin=\"round\"/>\n";
  };
  const auto cuboid=[&](const Vec3& c,const Vec3& size,const std::string& color) {
    const double x0=c.x-size.x/2,x1=c.x+size.x/2;
    const double y0=c.y-size.y/2,y1=c.y+size.y/2;
    const double z0=c.z-size.z/2,z1=c.z+size.z/2;
    const P top[4]={project(x0,y1,z0),project(x1,y1,z0),project(x1,y1,z1),project(x0,y1,z1)};
    const P xface[4]={project(x1,y0,z0),project(x1,y1,z0),project(x1,y1,z1),project(x1,y0,z1)};
    const P zface[4]={project(x0,y0,z1),project(x0,y1,z1),project(x1,y1,z1),project(x1,y0,z1)};
    poly(zface,4,color,"#18252d");
    poly(xface,4,"#"+std::string(color=="#9b7955"?"70543c":color=="#e3a72e"?"9c6a19":color=="#c95c59"?"813d3b":"405968"),"#18252d");
    poly(top,4,color,"#18252d");
  };
  out<<"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1200 560\" width=\"1200\" height=\"560\">\n"
     <<"<defs><linearGradient id=\"sky\" x2=\"0\" y2=\"1\"><stop stop-color=\"#172b3b\"/><stop offset=\"1\" stop-color=\"#344a4c\"/></linearGradient></defs>\n"
     <<"<rect width=\"1200\" height=\"560\" fill=\"url(#sky)\"/>\n";
  const P ground[4]={project(WorldSliceLayout::GroundMinX,0,WorldSliceLayout::GroundMinZ),
    project(WorldSliceLayout::GroundMaxX,0,WorldSliceLayout::GroundMinZ),
    project(WorldSliceLayout::GroundMaxX,0,WorldSliceLayout::GroundMaxZ),
    project(WorldSliceLayout::GroundMinX,0,WorldSliceLayout::GroundMaxZ)};
  poly(ground,4,"#40584b","#b3c5a5");
  // Subtle one-metre grid makes scale and player motion legible.
  for(int x=static_cast<int>(WorldSliceLayout::GroundMinX);x<=static_cast<int>(WorldSliceLayout::GroundMaxX);++x) {
    P a=project(x,.008,WorldSliceLayout::GroundMinZ),b=project(x,.008,WorldSliceLayout::GroundMaxZ);
    out<<"<path d=\"M"<<a.x<<" "<<a.y<<" L"<<b.x<<" "<<b.y<<"\" stroke=\"#789080\" stroke-opacity=\".28\"/>\n";
  }
  for(int z=static_cast<int>(WorldSliceLayout::GroundMinZ);z<=static_cast<int>(WorldSliceLayout::GroundMaxZ);++z) {
    P a=project(WorldSliceLayout::GroundMinX,.008,z),b=project(WorldSliceLayout::GroundMaxX,.008,z);
    out<<"<path d=\"M"<<a.x<<" "<<a.y<<" L"<<b.x<<" "<<b.y<<"\" stroke=\"#789080\" stroke-opacity=\".28\"/>\n";
  }
  std::vector<const PresentationBox*> boxes;
  for(const auto& box:workshop_presentation_boxes()) if(box.name.find("FloorSlab_")!=0) boxes.push_back(&box);
  std::sort(boxes.begin(),boxes.end(),[](const PresentationBox* a,const PresentationBox* b) {
    return (a->center.x+a->center.z)<(b->center.x+b->center.z);
  });
  for(const auto* box:boxes) {
    const bool wood=box->name.find("Workbench")==0 || box->name.find("WorkshopShelf_")==0 || box->name.find("Shelf")==0;
    const bool safety=box->name=="SafetyStripe";
    cuboid(box->center,box->size,safety?"#e3a72e":wood?"#9b7955":"#67849b");
  }
  const Vec3 fenceCenter((WorldSliceLayout::FenceMinX+WorldSliceLayout::FenceMaxX)/2,
    (WorldSliceLayout::FenceMinY+WorldSliceLayout::FenceMaxY)/2,
    (WorldSliceLayout::FenceMinZ+WorldSliceLayout::FenceMaxZ)/2);
  cuboid(fenceCenter,Vec3(WorldSliceLayout::FenceMaxX-WorldSliceLayout::FenceMinX,
    WorldSliceLayout::FenceMaxY-WorldSliceLayout::FenceMinY,
    WorldSliceLayout::FenceMaxZ-WorldSliceLayout::FenceMinZ),"#c95c59");
  bool collected=false;
  for(const auto& item:world.interactables()) if(item.id==WorldSliceLayout::ArtifactId) collected=item.activated;
  if(!collected) {
    P a=project(WorldSliceLayout::ArtifactX,WorldSliceLayout::ArtifactY,WorldSliceLayout::ArtifactZ);
    out<<"<circle cx=\""<<a.x<<"\" cy=\""<<a.y<<"\" r=\"13\" fill=\"#ffd94a\" stroke=\"#fff4b0\" stroke-width=\"3\"/>\n"
       <<"<circle cx=\""<<a.x<<"\" cy=\""<<a.y<<"\" r=\"23\" fill=\"none\" stroke=\"#ffd94a\" stroke-opacity=\".55\"/>\n";
  }
  const auto& player=world.player();
  const auto& pos=player.transform.position;
  P feet=project(pos.x,pos.y,pos.z),head=project(pos.x,pos.y+player.height,pos.z);
  out<<"<ellipse cx=\""<<feet.x<<"\" cy=\""<<feet.y+4<<"\" rx=\"15\" ry=\"7\" fill=\"#0d151a\" fill-opacity=\".5\"/>\n"
     <<"<path d=\"M"<<feet.x<<" "<<feet.y<<" L"<<head.x<<" "<<head.y+8<<"\" stroke=\"#48d5db\" stroke-width=\"13\" stroke-linecap=\"round\"/>\n"
     <<"<circle id=\"player\" cx=\""<<head.x<<"\" cy=\""<<head.y<<"\" r=\"9\" fill=\"#48d5db\" stroke=\"#efffff\" stroke-width=\"2\"/>\n"
     <<"<rect x=\"32\" y=\"24\" width=\"370\" height=\"76\" rx=\"12\" fill=\"#0d1822\" fill-opacity=\".88\" stroke=\"#8ca9a2\"/>\n"
     <<"<text x=\"52\" y=\"55\" fill=\"#ffffff\" font-size=\"20\" font-family=\"sans-serif\">WORKSHOP WORLD  /  ISO VIEW</text>\n"
     <<"<text x=\"52\" y=\"82\" fill=\"#c5d7d1\" font-size=\"15\" font-family=\"sans-serif\">Tick "<<world.tick()<<"  |  Artifact "<<(collected?"collected":"available")<<"</text>\n"
     <<"<text x=\"32\" y=\"530\" fill=\"#e6f0e9\" font-size=\"15\" font-family=\"sans-serif\">Shared simulation geometry and live player state — portable software preview, not a Unity/Unreal runtime capture.</text>\n</svg>\n";
  return out.good();
}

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
  std::cout << "WORKSHOP_CLI_READY commands: move X Z TICKS, jump, step TICKS, interact, save PATH, load PATH, render PATH, render_iso PATH, status, help, quit\n";
  std::string line;
  while(std::getline(std::cin,line)) {
    if(line.size()>512) { std::cout << "ERROR command too long\n"; continue; }
    std::istringstream input(line);
    std::string op,extra;
    if(!(input>>op) || op[0]=='#') continue;
    if(op=="quit") { if(input>>extra) {std::cout<<"ERROR quit arguments\n";continue;} break; }
    if(op=="help") { std::cout<<"HELP move X Z TICKS | jump | step TICKS | interact | save PATH | load PATH | render PATH | render_iso PATH | status | quit\n";continue; }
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
    if(op=="render") {
      std::string path;
      if(!(input>>path) || (input>>extra) || path.size()>240) {
        std::cout<<"ERROR render path argument\n";continue;
      }
      std::cout<<(render_map(world,path)?"RENDER_OK":"RENDER_FAIL")<<'\n';
      status(world);continue;
    }
    if(op=="render_iso") {
      std::string path;
      if(!(input>>path) || (input>>extra) || path.size()>240) {
        std::cout<<"ERROR render_iso path argument\n";continue;
      }
      std::cout<<(render_isometric(world,path)?"RENDER_ISO_OK":"RENDER_ISO_FAIL")<<'\n';
      status(world);continue;
    }
    if(op=="save" || op=="load") {
      std::string path;
      if(!(input>>path) || (input>>extra) || path.size()>240) {
        std::cout<<"ERROR path argument\n";continue;
      }
      if(op=="save") {
        const std::string bytes=world.save_snapshot();
        if(bytes.empty() || bytes.size()>16*1024*1024) {std::cout<<"SAVE_FAIL\n";continue;}
        // Preserve the previous valid save if a write fails. The temporary
        // file is owned by this CLI invocation, not an arbitrary shared file.
        const std::string temp=path+".gamecore-writing";
        std::ofstream out(temp.c_str(),std::ios::binary|std::ios::trunc);
        if(!out) { std::cout<<"SAVE_FAIL\n"; continue; }
        out.write(bytes.data(),static_cast<std::streamsize>(bytes.size()));
        out.flush();
        const bool written=out.good();
        out.close();
        if(!written || std::rename(temp.c_str(),path.c_str())!=0) {
          std::remove(temp.c_str());
          std::cout<<"SAVE_FAIL\n";
        } else std::cout<<"SAVE_OK\n";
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
