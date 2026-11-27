
#pragma once

#include "../Backend.h"
#include <list>

class GLRenderDevice;

class GLIndexBuffer : public IndexBuffer
{
public:
	~GLIndexBuffer();

	void Finalize();

	GLuint GetBuffer();

	GLRenderDevice* Device = nullptr;
	std::list<GLIndexBuffer*>::iterator ItBuffer;

private:
	GLuint mBuffer = 0;
};
